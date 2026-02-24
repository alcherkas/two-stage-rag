using TwoStageRag.Shared.Models;

namespace TwoStageRag.Shared;

public interface IVectorStore
{
    Task UpsertAsync(IReadOnlyList<ChunkRecord> chunks, CancellationToken cancellationToken);

    Task<IReadOnlyList<RetrievedChunk>> SearchAsync(
        float[] queryVector,
        int topK,
        FilterSpec? filter,
        CancellationToken cancellationToken);

    Task<int> CountAsync(CancellationToken cancellationToken);
}
