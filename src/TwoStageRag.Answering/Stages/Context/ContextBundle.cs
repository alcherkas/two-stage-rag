using TwoStageRag.Answering.Stages.Rerank;

namespace TwoStageRag.Answering.Stages.Context;

public sealed record ContextBundle(
    string ContextText,
    IReadOnlyList<RerankedChunk> IncludedChunks,
    int ApproxTokenCount);
