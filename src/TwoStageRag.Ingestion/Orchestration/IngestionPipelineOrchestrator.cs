using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using TwoStageRag.Ingestion.Configuration;
using TwoStageRag.Shared;
using TwoStageRag.Shared.Models;
using TwoStageRag.Ingestion.Stages.Chunk;

namespace TwoStageRag.Ingestion.Orchestration;

public sealed class IngestionPipelineOrchestrator(
    ITextChunker chunker,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    IVectorStore vectorStore,
    IOptions<ChunkingOptions> options) : IIngestionPipelineOrchestrator
{
    private readonly ITextChunker _chunker = chunker;
    private readonly IEmbeddingGenerator<string, Embedding<float>> _embeddingGenerator = embeddingGenerator;
    private readonly IVectorStore _vectorStore = vectorStore;
    private readonly ChunkingOptions _chunkingOptions = options.Value;

    public async Task<IngestResponse> IngestAsync(IngestRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Documents.Count == 0)
        {
            var currentCount = await _vectorStore.CountAsync(cancellationToken);
            return new IngestResponse(0, 0, currentCount);
        }

        var prepared = new List<ChunkRecord>();
        foreach (var document in request.Documents)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(document.Text) || string.IsNullOrWhiteSpace(document.DocId))
            {
                continue;
            }

            prepared.AddRange(_chunker.Chunk(document, _chunkingOptions));
        }

        if (prepared.Count == 0)
        {
            var noChunkCount = await _vectorStore.CountAsync(cancellationToken);
            return new IngestResponse(request.Documents.Count, 0, noChunkCount);
        }

        var embeddings = await _embeddingGenerator.GenerateAsync(
            values: prepared.Select(static chunk => chunk.Text),
            options: null,
            cancellationToken: cancellationToken);

        var withVectors = new List<ChunkRecord>(prepared.Count);
        for (var i = 0; i < prepared.Count; i++)
        {
            var chunk = prepared[i];
            var vector = embeddings[i].Vector.ToArray();

            withVectors.Add(chunk with
            {
                Vector = vector
            });
        }

        await _vectorStore.UpsertAsync(withVectors, cancellationToken);
        var total = await _vectorStore.CountAsync(cancellationToken);

        return new IngestResponse(
            DocumentsProcessed: request.Documents.Count,
            ChunksUpserted: withVectors.Count,
            TotalChunksInStore: total);
    }
}
