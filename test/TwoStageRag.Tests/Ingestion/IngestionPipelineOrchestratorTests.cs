using Microsoft.Extensions.Options;
using TwoStageRag.Ingestion.Configuration;
using TwoStageRag.Ingestion.Orchestration;
using TwoStageRag.Ingestion.Stages.Chunk;
using TwoStageRag.Ingestion.Stages.Index;
using TwoStageRag.Tests.Fakes;

namespace TwoStageRag.Tests.Ingestion;

public sealed class IngestionPipelineOrchestratorTests
{
    private static IngestionPipelineOrchestrator CreateOrchestrator(
        FakeEmbeddingGenerator? embedder = null,
        InMemoryVectorStore? store = null)
    {
        return new IngestionPipelineOrchestrator(
            chunker: new TokenChunker(),
            embeddingGenerator: embedder ?? new FakeEmbeddingGenerator(),
            vectorStore: store ?? new InMemoryVectorStore(),
            options: Options.Create(new ChunkingOptions()));
    }

    [Fact]
    public async Task IngestAsync_EmptyDocuments_ReturnsZeroChunks()
    {
        var orch = CreateOrchestrator();
        var result = await orch.IngestAsync(new IngestRequest(Array.Empty<IngestDocument>()), CancellationToken.None);

        Assert.Equal(0, result.DocumentsProcessed);
        Assert.Equal(0, result.ChunksUpserted);
    }

    [Fact]
    public async Task IngestAsync_SkipsBlanks_ProcessesNonBlanks()
    {
        var embedder = new FakeEmbeddingGenerator();
        var store = new InMemoryVectorStore();
        var orch = CreateOrchestrator(embedder, store);

        var docs = new[]
        {
            new IngestDocument("d1", "src", "s1", "hello world"),
            new IngestDocument("d2", "src", "s2", "   "), // blank
            new IngestDocument("d3", "src", "s3", "more text here"),
        };

        var result = await orch.IngestAsync(new IngestRequest(docs), CancellationToken.None);

        Assert.Equal(3, result.DocumentsProcessed);
        Assert.True(result.ChunksUpserted > 0);
        Assert.True(embedder.EmbeddedValues.Count > 0);
        Assert.Equal(result.ChunksUpserted, await store.CountAsync(CancellationToken.None));
    }

    [Fact]
    public async Task IngestAsync_StoresChunksWithVectors()
    {
        var store = new InMemoryVectorStore();
        var orch = CreateOrchestrator(store: store);

        var docs = new[] { new IngestDocument("d1", "src", "s1", "some meaningful text for chunking") };
        await orch.IngestAsync(new IngestRequest(docs), CancellationToken.None);

        var results = await store.SearchAsync(new float[] { 1f, 0f, 0f }, 10, null, CancellationToken.None);
        Assert.NotEmpty(results);
        Assert.True(results[0].Chunk.Vector.Length > 0);
    }
}
