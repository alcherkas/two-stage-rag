using TwoStageRag.Shared.Models;
using TwoStageRag.Answering.Stages.Rerank;

namespace TwoStageRag.Tests.Fakes;

public sealed class FakeReranker : IReranker
{
    public float FixedScore { get; set; } = 0.9f;

    public Task<IReadOnlyList<RerankedChunk>> RerankAsync(
        string query,
        IReadOnlyList<RetrievedChunk> candidates,
        int topN,
        CancellationToken cancellationToken)
    {
        var reranked = candidates
            .Select((c, i) => new RerankedChunk(c, FixedScore - (i * 0.05f)))
            .OrderByDescending(static r => r.RerankScore)
            .Take(topN)
            .ToArray();

        return Task.FromResult<IReadOnlyList<RerankedChunk>>(reranked);
    }
}
