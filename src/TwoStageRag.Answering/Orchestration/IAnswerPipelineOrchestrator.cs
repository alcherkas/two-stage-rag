using TwoStageRag.Answering.Contracts;
using TwoStageRag.Shared.Tracing;

namespace TwoStageRag.Answering.Orchestration;

public interface IAnswerPipelineOrchestrator
{
    Task<RagResponse> AnswerAsync(RagRequest request, CancellationToken cancellationToken);
    Task<RagResponse> AnswerAsync(RagRequest request, PipelineTracer? tracer, CancellationToken cancellationToken);
}
