using TwoStageRag.Shared.Models;

namespace TwoStageRag.Answering.Stages.Rerank;

public interface IReranker
{
    Task<IReadOnlyList<RerankedChunk>> RerankAsync(
        string query,
        IReadOnlyList<RetrievedChunk> candidates,
        int topN,
        CancellationToken cancellationToken);
}
