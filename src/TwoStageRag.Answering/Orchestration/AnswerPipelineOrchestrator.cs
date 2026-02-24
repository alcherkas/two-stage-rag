using Microsoft.Agents.AI;
using Microsoft.Extensions.Options;
using TwoStageRag.Answering.Configuration;
using TwoStageRag.Answering.Contracts;
using TwoStageRag.Answering.Stages.Context;
using TwoStageRag.Answering.Stages.Generate;
using TwoStageRag.Answering.Stages.Rerank;
using TwoStageRag.Answering.Stages.Retrieve;
using TwoStageRag.Answering.Threading;
using TwoStageRag.Shared.Models;

namespace TwoStageRag.Answering.Orchestration;

public sealed class AnswerPipelineOrchestrator(
    IRetriever retriever,
    IReranker reranker,
    IContextBuilder contextBuilder,
    AIAgent agent,
    IAgentThreadRegistry threadRegistry,
    IOptions<RetrievalOptions> retrievalOptions,
    IOptions<RerankOptions> rerankOptions,
    IOptions<ContextOptions> contextOptions,
    IOptions<GenerationOptions> generationOptions) : IAnswerPipelineOrchestrator
{
    private readonly IRetriever _retriever = retriever;
    private readonly IReranker _reranker = reranker;
    private readonly IContextBuilder _contextBuilder = contextBuilder;
    private readonly AIAgent _agent = agent;
    private readonly IAgentThreadRegistry _threadRegistry = threadRegistry;
    private readonly RetrievalOptions _retrievalOptions = retrievalOptions.Value;
    private readonly RerankOptions _rerankOptions = rerankOptions.Value;
    private readonly ContextOptions _contextOptions = contextOptions.Value;
    private readonly GenerationOptions _generationOptions = generationOptions.Value;

    public async Task<RagResponse> AnswerAsync(RagRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Query))
        {
            throw new ArgumentException("Query is required.", nameof(request));
        }

        var topKRetrieve = request.TopKRetrieve ?? _retrievalOptions.TopK;
        var topKRerank = request.TopKRerank ?? _rerankOptions.TopN;

        var retrieved = await _retriever.RetrieveAsync(
            query: new QueryInput(request.Query),
            topK: topKRetrieve,
            filter: request.Filter,
            cancellationToken: cancellationToken);

        var reranked = await _reranker.RerankAsync(
            query: request.Query,
            candidates: retrieved,
            topN: topKRerank,
            cancellationToken: cancellationToken);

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

        var context = await _contextBuilder.BuildAsync(
            chunks: reranked,
            maxTokens: _contextOptions.MaxTokens,
            cancellationToken: cancellationToken);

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

        var thread = _threadRegistry.GetOrCreate(_agent, conversationId);
        var runResponse = await _agent.RunAsync(
            message: prompt,
            thread: thread,
            options: null,
            cancellationToken: cancellationToken);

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
            Answer: runResponse.Text,
            InsufficientEvidence: false,
            ConversationId: conversationId,
            Citations: citations,
            RetrievedCount: retrieved.Count,
            RerankedCount: reranked.Count);
    }
}
