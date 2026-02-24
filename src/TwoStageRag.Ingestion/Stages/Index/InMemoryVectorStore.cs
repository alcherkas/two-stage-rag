using System.Collections.Concurrent;
using TwoStageRag.Shared;
using TwoStageRag.Shared.Models;

namespace TwoStageRag.Ingestion.Stages.Index;

public sealed class InMemoryVectorStore : IVectorStore
{
    private readonly ConcurrentDictionary<string, ChunkRecord> _chunks = new(StringComparer.Ordinal);

    public Task UpsertAsync(IReadOnlyList<ChunkRecord> chunks, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chunks);

        foreach (var chunk in chunks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _chunks[chunk.ChunkId] = chunk;
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<RetrievedChunk>> SearchAsync(
        float[] queryVector,
        int topK,
        FilterSpec? filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(queryVector);

        var filtered = _chunks.Values.Where(chunk => MatchesFilter(chunk, filter));
        var scored = new List<RetrievedChunk>();

        foreach (var chunk in filtered)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (chunk.Vector.Length == 0)
            {
                continue;
            }

            var score = Cosine(queryVector, chunk.Vector);
            scored.Add(new RetrievedChunk(chunk, score));
        }

        var result = scored
            .OrderByDescending(static item => item.Score)
            .Take(Math.Max(1, topK))
            .ToArray();

        return Task.FromResult<IReadOnlyList<RetrievedChunk>>(result);
    }

    public Task<int> CountAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_chunks.Count);
    }

    private static bool MatchesFilter(ChunkRecord chunk, FilterSpec? filter)
    {
        if (filter is null)
        {
            return true;
        }

        if (filter.Sources is { Count: > 0 })
        {
            var sourceMatch = filter.Sources.Any(source =>
                string.Equals(source, chunk.Source, StringComparison.OrdinalIgnoreCase));
            if (!sourceMatch)
            {
                return false;
            }
        }

        if (filter.Tags is { Count: > 0 })
        {
            var tagMatch = chunk.Tags.Any(chunkTag =>
                filter.Tags.Any(filterTag =>
                    string.Equals(filterTag, chunkTag, StringComparison.OrdinalIgnoreCase)));
            if (!tagMatch)
            {
                return false;
            }
        }

        return true;
    }

    private static float Cosine(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        var length = Math.Min(left.Length, right.Length);
        var dot = 0f;
        var normLeft = 0f;
        var normRight = 0f;

        for (var i = 0; i < length; i++)
        {
            dot += left[i] * right[i];
            normLeft += left[i] * left[i];
            normRight += right[i] * right[i];
        }

        if (normLeft <= 0 || normRight <= 0)
        {
            return 0f;
        }

        return dot / (float)(Math.Sqrt(normLeft) * Math.Sqrt(normRight));
    }
}
