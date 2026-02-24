using TwoStageRag.Shared.Models;

namespace TwoStageRag.Answering.Stages.Rerank;

public sealed record RerankedChunk(RetrievedChunk Retrieved, float RerankScore);
