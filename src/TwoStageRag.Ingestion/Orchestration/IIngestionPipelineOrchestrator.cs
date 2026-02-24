namespace TwoStageRag.Ingestion.Orchestration;

public interface IIngestionPipelineOrchestrator
{
    Task<IngestResponse> IngestAsync(IngestRequest request, CancellationToken cancellationToken);
}
