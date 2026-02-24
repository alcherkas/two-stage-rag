using TwoStageRag.Answering.Stages.Rerank;

namespace TwoStageRag.Answering.Stages.Context;

public interface IContextBuilder
{
    Task<ContextBundle> BuildAsync(
        IReadOnlyList<RerankedChunk> chunks,
        int maxTokens,
        CancellationToken cancellationToken);
}
