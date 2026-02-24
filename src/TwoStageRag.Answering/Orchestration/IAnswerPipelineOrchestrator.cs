using TwoStageRag.Answering.Contracts;

namespace TwoStageRag.Answering.Orchestration;

public interface IAnswerPipelineOrchestrator
{
    Task<RagResponse> AnswerAsync(RagRequest request, CancellationToken cancellationToken);
}
