using TwoStageRag.Answering.Stages.Context;
using TwoStageRag.Answering.Stages.Rerank;
using TwoStageRag.Shared.Models;

namespace TwoStageRag.Tests.Answering;

public sealed class ContextBuilderTests
{
    private readonly ContextBuilder _builder = new();

    private static RerankedChunk MakeReranked(string text, float rerankScore, string docId = "d1")
    {
        var chunk = new ChunkRecord(
            ChunkId: $"{docId}:0",
            DocId: docId,
            Source: "src",
            Section: "s1",
            Text: text,
            TokenCount: text.Split(' ').Length,
            Tags: Array.Empty<string>(),
            UpdatedAt: DateTimeOffset.UtcNow,
            Vector: Array.Empty<float>());

        return new RerankedChunk(new RetrievedChunk(chunk, 0.8f), rerankScore);
    }

    [Fact]
    public async Task BuildAsync_EmptyChunks_ReturnsEmptyBundle()
    {
        var result = await _builder.BuildAsync(Array.Empty<RerankedChunk>(), 1000, CancellationToken.None);
        Assert.Equal(string.Empty, result.ContextText);
        Assert.Empty(result.IncludedChunks);
        Assert.Equal(0, result.ApproxTokenCount);
    }

    [Fact]
    public async Task BuildAsync_OrdersByRerankScore()
    {
        var chunks = new[]
        {
            MakeReranked("low score text", 0.3f, "d1"),
            MakeReranked("high score text", 0.9f, "d2"),
            MakeReranked("mid score text", 0.6f, "d3"),
        };

        var result = await _builder.BuildAsync(chunks, 10000, CancellationToken.None);

        Assert.Equal(3, result.IncludedChunks.Count);
        Assert.Equal(0.9f, result.IncludedChunks[0].RerankScore);
        Assert.Equal(0.6f, result.IncludedChunks[1].RerankScore);
        Assert.Equal(0.3f, result.IncludedChunks[2].RerankScore);
    }

    [Fact]
    public async Task BuildAsync_RespectsTokenBudget()
    {
        var longText = string.Join(" ", Enumerable.Range(0, 500).Select(i => $"word{i}"));
        var chunks = new[]
        {
            MakeReranked(longText, 0.9f, "d1"),
            MakeReranked(longText, 0.8f, "d2"),
        };

        var result = await _builder.BuildAsync(chunks, 200, CancellationToken.None);

        Assert.True(result.ApproxTokenCount <= 200);
        Assert.True(result.IncludedChunks.Count < 2);
    }

    [Fact]
    public async Task BuildAsync_DeduplicatesIdenticalText()
    {
        var chunks = new[]
        {
            MakeReranked("same text here", 0.9f, "d1"),
            MakeReranked("same text here", 0.8f, "d2"),
        };

        var result = await _builder.BuildAsync(chunks, 10000, CancellationToken.None);

        Assert.Single(result.IncludedChunks);
    }

    [Fact]
    public async Task BuildAsync_ContextTextContainsMetadata()
    {
        var chunks = new[] { MakeReranked("test content", 0.9f) };
        var result = await _builder.BuildAsync(chunks, 10000, CancellationToken.None);

        Assert.Contains("doc_id=d1", result.ContextText);
        Assert.Contains("test content", result.ContextText);
    }
}
