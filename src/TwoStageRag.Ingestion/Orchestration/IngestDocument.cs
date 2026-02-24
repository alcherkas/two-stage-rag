namespace TwoStageRag.Ingestion.Orchestration;

public sealed record IngestDocument(
    string DocId,
    string Source,
    string Section,
    string Text,
    IReadOnlyList<string>? Tags = null,
    DateTimeOffset? UpdatedAt = null);
