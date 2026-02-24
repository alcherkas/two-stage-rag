using Microsoft.Agents.AI;
using Microsoft.Extensions.Options;
using TwoStageRag.Answering.Configuration;
using TwoStageRag.Answering.Contracts;
using TwoStageRag.Answering.Orchestration;
using TwoStageRag.Answering.Stages.Context;
using TwoStageRag.Answering.Stages.Rerank;
using TwoStageRag.Answering.Threading;
using TwoStageRag.Shared.Models;
using TwoStageRag.Tests.Fakes;

namespace TwoStageRag.Tests.Answering;

public sealed class AnswerPipelineOrchestratorTests
{
    private static ChunkRecord MakeChunk(string id, string text, string docId = "d1")
    {
        return new ChunkRecord(
            ChunkId: id,
            DocId: docId,
            Source: "src",
            Section: "s1",
            Text: text,
            TokenCount: text.Split(' ').Length,
            Tags: Array.Empty<string>(),
            UpdatedAt: DateTimeOffset.UtcNow,
            Vector: new[] { 1f, 0f, 0f });
    }

    private static AnswerPipelineOrchestrator CreateOrchestrator(
        FakeRetriever? retriever = null,
        FakeReranker? reranker = null,
        FakeChatClient? chatClient = null)
    {
        var client = chatClient ?? new FakeChatClient();
        var agent = new ChatClientAgent(chatClient: client, name: "test-agent");

        return new AnswerPipelineOrchestrator(
            retriever: retriever ?? new FakeRetriever(),
            reranker: reranker ?? new FakeReranker(),
            contextBuilder: new ContextBuilder(),
            agent: agent,
            threadRegistry: new InMemoryAgentThreadRegistry(),
            retrievalOptions: Options.Create(new RetrievalOptions()),
            rerankOptions: Options.Create(new RerankOptions()),
            contextOptions: Options.Create(new ContextOptions()),
            generationOptions: Options.Create(new GenerationOptions()));
    }

    [Fact]
    public async Task AnswerAsync_InsufficientEvidence_WhenRerankedEmpty()
    {
        var retriever = new FakeRetriever { Results = Array.Empty<RetrievedChunk>() };
        var reranker = new FakeReranker();
        var orch = CreateOrchestrator(retriever, reranker);

        var result = await orch.AnswerAsync(new RagRequest("test query"), CancellationToken.None);

        Assert.True(result.InsufficientEvidence);
        Assert.Contains("Insufficient evidence", result.Answer);
    }

    [Fact]
    public async Task AnswerAsync_InsufficientEvidence_WhenScoreBelowThreshold()
    {
        var chunk = MakeChunk("c1", "some text");
        var retriever = new FakeRetriever
        {
            Results = new[] { new RetrievedChunk(chunk, 0.5f) }
        };
        var reranker = new FakeReranker { FixedScore = 0.1f };
        var orch = CreateOrchestrator(retriever, reranker);

        var result = await orch.AnswerAsync(new RagRequest("test query"), CancellationToken.None);

        Assert.True(result.InsufficientEvidence);
    }

    [Fact]
    public async Task AnswerAsync_HappyPath_ReturnsCitations()
    {
        var chunk = MakeChunk("c1", "relevant text about topic");
        var retriever = new FakeRetriever
        {
            Results = new[] { new RetrievedChunk(chunk, 0.85f) }
        };
        var reranker = new FakeReranker { FixedScore = 0.9f };
        var chatClient = new FakeChatClient { FixedResponse = "The answer is 42." };
        var orch = CreateOrchestrator(retriever, reranker, chatClient);

        var result = await orch.AnswerAsync(new RagRequest("what is the answer?"), CancellationToken.None);

        Assert.False(result.InsufficientEvidence);
        Assert.Contains("42", result.Answer);
        Assert.NotEmpty(result.Citations);
        Assert.Equal("d1", result.Citations[0].DocId);
        Assert.NotNull(result.ConversationId);
    }

    [Fact]
    public async Task AnswerAsync_ReusesConversationId()
    {
        var chunk = MakeChunk("c1", "relevant text");
        var retriever = new FakeRetriever
        {
            Results = new[] { new RetrievedChunk(chunk, 0.85f) }
        };
        var reranker = new FakeReranker { FixedScore = 0.9f };
        var orch = CreateOrchestrator(retriever, reranker);

        var result = await orch.AnswerAsync(
            new RagRequest("test", ConversationId: "my-conv-1"), CancellationToken.None);

        Assert.Equal("my-conv-1", result.ConversationId);
    }

    [Fact]
    public async Task AnswerAsync_EmptyQuery_Throws()
    {
        var orch = CreateOrchestrator();
        await Assert.ThrowsAsync<ArgumentException>(
            () => orch.AnswerAsync(new RagRequest(""), CancellationToken.None));
    }
}
