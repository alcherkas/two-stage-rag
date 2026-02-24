namespace TwoStageRag.Ingestion.Orchestration;

public sealed record IngestResponse(
    int DocumentsProcessed,
    int ChunksUpserted,
    int TotalChunksInStore);
