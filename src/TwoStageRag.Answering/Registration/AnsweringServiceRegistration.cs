using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TwoStageRag.Answering.Orchestration;
using TwoStageRag.Answering.Stages.Context;
using TwoStageRag.Answering.Stages.Generate;
using TwoStageRag.Answering.Stages.Rerank;
using TwoStageRag.Answering.Stages.Retrieve;
using TwoStageRag.Answering.Threading;

namespace TwoStageRag.Answering.Registration;

public static class AnsweringServiceRegistration
{
    public static IServiceCollection AddAnswering(this IServiceCollection services)
    {
        services.AddSingleton<IRetriever, VectorRetriever>();
        services.AddSingleton<IReranker, OnnxCrossEncoderReranker>();
        services.AddSingleton<IContextBuilder, ContextBuilder>();
        services.AddSingleton<IAgentThreadRegistry, InMemoryAgentThreadRegistry>();

        services.AddSingleton<IChatClient, OnnxGenAiChatGateway>();
        services.AddSingleton<AIAgent>(sp =>
            new ChatClientAgent(
                chatClient: sp.GetRequiredService<IChatClient>(),
                instructions: "You are a grounded RAG answering agent.",
                name: "two-stage-rag-agent",
                description: "Local two-stage retrieval + rerank answer agent.",
                tools: null,
                loggerFactory: sp.GetRequiredService<ILoggerFactory>(),
                services: sp));

        services.AddSingleton<IAnswerPipelineOrchestrator, AnswerPipelineOrchestrator>();

        return services;
    }
}
