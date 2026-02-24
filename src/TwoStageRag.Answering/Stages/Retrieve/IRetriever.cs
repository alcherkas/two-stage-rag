using TwoStageRag.Shared.Models;

namespace TwoStageRag.Answering.Stages.Retrieve;

public interface IRetriever
{
    Task<IReadOnlyList<RetrievedChunk>> RetrieveAsync(
        QueryInput query,
        int topK,
        FilterSpec? filter,
        CancellationToken cancellationToken);
}
