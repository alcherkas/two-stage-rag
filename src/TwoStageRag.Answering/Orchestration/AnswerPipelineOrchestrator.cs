using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using TwoStageRag.Answering.Configuration;
using TwoStageRag.Answering.Contracts;
using TwoStageRag.Answering.Stages.Context;
using TwoStageRag.Answering.Stages.Generate;
using TwoStageRag.Answering.Stages.Rerank;
using TwoStageRag.Answering.Stages.Retrieve;
using TwoStageRag.Shared.Models;
using TwoStageRag.Shared.Tracing;

namespace TwoStageRag.Answering.Orchestration;

public sealed class AnswerPipelineOrchestrator(
    IRetriever retriever,
    IReranker reranker,
    IContextBuilder contextBuilder,
    IChatClient chatClient,
    IOptions<RetrievalOptions> retrievalOptions,
    IOptions<RerankOptions> rerankOptions,
    IOptions<ContextOptions> contextOptions,
    IOptions<GenerationOptions> generationOptions) : IAnswerPipelineOrchestrator
{
    private readonly IRetriever _retriever = retriever;
    private readonly IReranker _reranker = reranker;
    private readonly IContextBuilder _contextBuilder = contextBuilder;
    private readonly IChatClient _chatClient = chatClient;
    private readonly RetrievalOptions _retrievalOptions = retrievalOptions.Value;
    private readonly RerankOptions _rerankOptions = rerankOptions.Value;
    private readonly ContextOptions _contextOptions = contextOptions.Value;
    private readonly GenerationOptions _generationOptions = generationOptions.Value;

    public Task<RagResponse> AnswerAsync(RagRequest request, CancellationToken cancellationToken)
        => AnswerAsync(request, null, cancellationToken);

    public async Task<RagResponse> AnswerAsync(RagRequest request, PipelineTracer? tracer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Query))
        {
            throw new ArgumentException("Query is required.", nameof(request));
        }

        var topKRetrieve = request.TopKRetrieve ?? _retrievalOptions.TopK;
        var topKRerank = request.TopKRerank ?? _rerankOptions.TopN;

        // Stage 1: Retrieve
        tracer?.Start("Retrieve");
        var retrieved = await _retriever.RetrieveAsync(
            query: new QueryInput(request.Query),
            topK: topKRetrieve,
            filter: request.Filter,
            cancellationToken: cancellationToken);
        tracer?.Complete("Retrieve", new { Count = retrieved.Count, TopK = topKRetrieve, Items = retrieved });

        // Stage 2: Rerank
        tracer?.Start("Rerank");
        var reranked = await _reranker.RerankAsync(
            query: request.Query,
            candidates: retrieved,
            topN: topKRerank,
            cancellationToken: cancellationToken);
        tracer?.Complete("Rerank", new { Count = reranked.Count, TopN = topKRerank, Threshold = _rerankOptions.MinScoreThreshold, Items = reranked });

        var conversationId = string.IsNullOrWhiteSpace(request.ConversationId)
            ? Guid.NewGuid().ToString("N")
            : request.ConversationId;

        if (reranked.Count == 0 || reranked[0].RerankScore < _rerankOptions.MinScoreThreshold)
        {
            return new RagResponse(
                Answer: "Insufficient evidence in indexed documents. Provide more context or ingest additional material.",
                InsufficientEvidence: true,
                ConversationId: conversationId,
                Citations: Array.Empty<Citation>(),
                RetrievedCount: retrieved.Count,
                RerankedCount: reranked.Count);
        }

        // Stage 3: Context
        tracer?.Start("Context");
        var context = await _contextBuilder.BuildAsync(
            chunks: reranked,
            maxTokens: _contextOptions.MaxTokens,
            cancellationToken: cancellationToken);
        tracer?.Complete("Context", new { IncludedCount = context.IncludedChunks.Count, TokenBudget = _contextOptions.MaxTokens, context.ContextText });

        if (context.IncludedChunks.Count == 0)
        {
            return new RagResponse(
                Answer: "Insufficient evidence after context budget filtering.",
                InsufficientEvidence: true,
                ConversationId: conversationId,
                Citations: Array.Empty<Citation>(),
                RetrievedCount: retrieved.Count,
                RerankedCount: reranked.Count);
        }

        var prompt = RagPromptComposer.Compose(
            systemInstructions: _generationOptions.SystemInstructions,
            question: request.Query,
            context: context);

        // Stage 4: Generate
        tracer?.Start("Generate");
        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, _generationOptions.SystemInstructions),
            new(ChatRole.User, prompt)
        };
        var chatResponse = await _chatClient.GetResponseAsync(messages, cancellationToken: cancellationToken);
        var answerText = chatResponse.Text ?? string.Empty;
        tracer?.Complete("Generate", new { Prompt = prompt, Answer = answerText });

        var citations = context.IncludedChunks
            .Select(static item =>
                new Citation(
                    DocId: item.Retrieved.Chunk.DocId,
                    Source: item.Retrieved.Chunk.Source,
                    Section: item.Retrieved.Chunk.Section,
                    RetrievalScore: item.Retrieved.Score,
                    RerankScore: item.RerankScore))
            .ToArray();

        return new RagResponse(
            Answer: answerText,
            InsufficientEvidence: false,
            ConversationId: conversationId,
            Citations: citations,
            RetrievedCount: retrieved.Count,
            RerankedCount: reranked.Count);
    }
}
