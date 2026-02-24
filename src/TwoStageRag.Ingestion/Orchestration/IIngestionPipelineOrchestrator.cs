using TwoStageRag.Shared.Tracing;

namespace TwoStageRag.Ingestion.Orchestration;

public interface IIngestionPipelineOrchestrator
{
    Task<IngestResponse> IngestAsync(IngestRequest request, CancellationToken cancellationToken);
    Task<IngestResponse> IngestAsync(IngestRequest request, PipelineTracer? tracer, CancellationToken cancellationToken);
}
