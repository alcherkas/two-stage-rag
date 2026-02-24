namespace TwoStageRag.Answering.Contracts;

public sealed record Citation(
    string DocId,
    string Source,
    string Section,
    float RetrievalScore,
    float RerankScore);
