namespace TwoStageRag.Ingestion.Orchestration;

public sealed record IngestRequest(IReadOnlyList<IngestDocument> Documents);
