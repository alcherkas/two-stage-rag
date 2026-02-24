using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using TwoStageRag.Answering.Orchestration;
using TwoStageRag.Answering.Stages.Context;
using TwoStageRag.Answering.Stages.Generate;
using TwoStageRag.Answering.Stages.Rerank;
using TwoStageRag.Answering.Stages.Retrieve;

namespace TwoStageRag.Answering.Registration;

public static class AnsweringServiceRegistration
{
    public static IServiceCollection AddAnswering(this IServiceCollection services)
    {
        services.AddSingleton<IRetriever, VectorRetriever>();
        services.AddSingleton<IReranker, OnnxCrossEncoderReranker>();
        services.AddSingleton<IContextBuilder, ContextBuilder>();

        services.AddSingleton<IChatClient, OnnxGenAiChatGateway>();

        services.AddSingleton<IAnswerPipelineOrchestrator, AnswerPipelineOrchestrator>();

        return services;
    }
}
