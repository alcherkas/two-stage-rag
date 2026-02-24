namespace TwoStageRag.Answering.Contracts;

public sealed record RagResponse(
    string Answer,
    bool InsufficientEvidence,
    string ConversationId,
    IReadOnlyList<Citation> Citations,
    int RetrievedCount,
    int RerankedCount);
