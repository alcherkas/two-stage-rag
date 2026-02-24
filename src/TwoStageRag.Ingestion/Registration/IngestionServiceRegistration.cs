using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using TwoStageRag.Ingestion.Orchestration;
using TwoStageRag.Ingestion.Stages.Chunk;
using TwoStageRag.Ingestion.Stages.Embed;
using TwoStageRag.Ingestion.Stages.Extract;

namespace TwoStageRag.Ingestion.Registration;

public static class IngestionServiceRegistration
{
    public static IServiceCollection AddIngestion(this IServiceCollection services)
    {
        services.AddSingleton<ITextChunker, TokenChunker>();
        services.AddSingleton<IPdfTextExtractor, PdfPigTextExtractor>();
        services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>, OnnxEmbeddingGenerator>();
        services.AddSingleton<IIngestionPipelineOrchestrator, IngestionPipelineOrchestrator>();

        return services;
    }
}
