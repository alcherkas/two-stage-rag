using TwoStageRag.Shared.Models;
using TwoStageRag.Answering.Stages.Retrieve;

namespace TwoStageRag.Tests.Fakes;

public sealed class FakeRetriever : IRetriever
{
    public IReadOnlyList<RetrievedChunk> Results { get; set; } = Array.Empty<RetrievedChunk>();

    public Task<IReadOnlyList<RetrievedChunk>> RetrieveAsync(
        QueryInput query,
        int topK,
        FilterSpec? filter,
        CancellationToken cancellationToken)
    {
        return Task.FromResult(Results);
    }
}
