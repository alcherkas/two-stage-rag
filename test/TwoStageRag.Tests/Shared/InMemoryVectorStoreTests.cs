using TwoStageRag.Shared.Models;
using TwoStageRag.Ingestion.Stages.Index;

namespace TwoStageRag.Tests.Shared;

public sealed class InMemoryVectorStoreTests
{
    private readonly InMemoryVectorStore _store = new();

    private static ChunkRecord MakeChunk(
        string id,
        float[] vector,
        string source = "src",
        string[] tags = null!)
    {
        return new ChunkRecord(
            ChunkId: id,
            DocId: "d1",
            Source: source,
            Section: "s1",
            Text: $"text for {id}",
            TokenCount: 5,
            Tags: tags ?? Array.Empty<string>(),
            UpdatedAt: DateTimeOffset.UtcNow,
            Vector: vector);
    }

    [Fact]
    public async Task CountAsync_EmptyStore_ReturnsZero()
    {
        Assert.Equal(0, await _store.CountAsync(CancellationToken.None));
    }

    [Fact]
    public async Task UpsertAsync_AddsChunks()
    {
        var chunks = new[] { MakeChunk("c1", new[] { 1f, 0f, 0f }), MakeChunk("c2", new[] { 0f, 1f, 0f }) };
        await _store.UpsertAsync(chunks, CancellationToken.None);
        Assert.Equal(2, await _store.CountAsync(CancellationToken.None));
    }

    [Fact]
    public async Task UpsertAsync_OverwritesSameId()
    {
        await _store.UpsertAsync(new[] { MakeChunk("c1", new[] { 1f, 0f, 0f }) }, CancellationToken.None);
        await _store.UpsertAsync(new[] { MakeChunk("c1", new[] { 0f, 1f, 0f }) }, CancellationToken.None);
        Assert.Equal(1, await _store.CountAsync(CancellationToken.None));
    }

    [Fact]
    public async Task SearchAsync_ReturnsByCosineOrder()
    {
        await _store.UpsertAsync(new[]
        {
            MakeChunk("c1", new[] { 1f, 0f, 0f }),
            MakeChunk("c2", new[] { 0.9f, 0.1f, 0f }),
            MakeChunk("c3", new[] { 0f, 0f, 1f }),
        }, CancellationToken.None);

        var results = await _store.SearchAsync(
            new[] { 1f, 0f, 0f }, topK: 3, filter: null, CancellationToken.None);

        Assert.Equal(3, results.Count);
        Assert.Equal("c1", results[0].Chunk.ChunkId);
    }

    [Fact]
    public async Task SearchAsync_RespectsTopK()
    {
        await _store.UpsertAsync(new[]
        {
            MakeChunk("c1", new[] { 1f, 0f, 0f }),
            MakeChunk("c2", new[] { 0.9f, 0.1f, 0f }),
            MakeChunk("c3", new[] { 0f, 0f, 1f }),
        }, CancellationToken.None);

        var results = await _store.SearchAsync(
            new[] { 1f, 0f, 0f }, topK: 1, filter: null, CancellationToken.None);

        Assert.Single(results);
    }

    [Fact]
    public async Task SearchAsync_FiltersBySource()
    {
        await _store.UpsertAsync(new[]
        {
            MakeChunk("c1", new[] { 1f, 0f, 0f }, source: "a.md"),
            MakeChunk("c2", new[] { 0.9f, 0.1f, 0f }, source: "b.md"),
        }, CancellationToken.None);

        var filter = new FilterSpec(Sources: new[] { "a.md" });
        var results = await _store.SearchAsync(
            new[] { 1f, 0f, 0f }, topK: 10, filter: filter, CancellationToken.None);

        Assert.Single(results);
        Assert.Equal("c1", results[0].Chunk.ChunkId);
    }

    [Fact]
    public async Task SearchAsync_FiltersByTag()
    {
        await _store.UpsertAsync(new[]
        {
            MakeChunk("c1", new[] { 1f, 0f, 0f }, tags: new[] { "rag" }),
            MakeChunk("c2", new[] { 0.9f, 0.1f, 0f }, tags: new[] { "other" }),
        }, CancellationToken.None);

        var filter = new FilterSpec(Tags: new[] { "rag" });
        var results = await _store.SearchAsync(
            new[] { 1f, 0f, 0f }, topK: 10, filter: filter, CancellationToken.None);

        Assert.Single(results);
        Assert.Equal("c1", results[0].Chunk.ChunkId);
    }

    [Fact]
    public async Task SearchAsync_SkipsChunksWithEmptyVector()
    {
        await _store.UpsertAsync(new[]
        {
            MakeChunk("c1", Array.Empty<float>()),
            MakeChunk("c2", new[] { 1f, 0f, 0f }),
        }, CancellationToken.None);

        var results = await _store.SearchAsync(
            new[] { 1f, 0f, 0f }, topK: 10, filter: null, CancellationToken.None);

        Assert.Single(results);
        Assert.Equal("c2", results[0].Chunk.ChunkId);
    }
}
