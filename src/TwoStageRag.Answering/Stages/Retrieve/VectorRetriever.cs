using Microsoft.Extensions.AI;
using TwoStageRag.Shared.Models;
using TwoStageRag.Shared;

namespace TwoStageRag.Answering.Stages.Retrieve;

public sealed class VectorRetriever(
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    IVectorStore vectorStore) : IRetriever
{
    private readonly IEmbeddingGenerator<string, Embedding<float>> _embeddingGenerator = embeddingGenerator;
    private readonly IVectorStore _vectorStore = vectorStore;

    public async Task<IReadOnlyList<RetrievedChunk>> RetrieveAsync(
        QueryInput query,
        int topK,
        FilterSpec? filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var embeddings = await _embeddingGenerator.GenerateAsync(
            values: new[] { query.Query },
            options: null,
            cancellationToken: cancellationToken);

        if (embeddings.Count == 0)
        {
            return Array.Empty<RetrievedChunk>();
        }

        var vector = embeddings[0].Vector.ToArray();

        return await _vectorStore.SearchAsync(
            queryVector: vector,
            topK: topK,
            filter: filter,
            cancellationToken: cancellationToken);
    }
}
