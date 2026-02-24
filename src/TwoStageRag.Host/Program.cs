using TwoStageRag.Answering.Configuration;
using TwoStageRag.Answering.Contracts;
using TwoStageRag.Answering.Orchestration;
using TwoStageRag.Answering.Registration;
using TwoStageRag.Host.Handlers;
using TwoStageRag.Ingestion.Configuration;
using TwoStageRag.Ingestion.Orchestration;
using TwoStageRag.Ingestion.Registration;
using TwoStageRag.Ingestion.Stages.Index;
using TwoStageRag.Shared;
using TwoStageRag.Shared.Onnx;
using TwoStageRag.VectorStore.Postgres;

EnsureOnnxRuntimeNativeAlias();

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<OnnxModelOptions>(builder.Configuration.GetSection("Onnx"));
builder.Services.Configure<ChunkingOptions>(builder.Configuration.GetSection("Rag:Chunking"));
builder.Services.Configure<PdfIngestionOptions>(builder.Configuration.GetSection("PdfIngestion"));
builder.Services.Configure<RetrievalOptions>(builder.Configuration.GetSection("Rag:Retrieval"));
builder.Services.Configure<RerankOptions>(builder.Configuration.GetSection("Rag:Rerank"));
builder.Services.Configure<ContextOptions>(builder.Configuration.GetSection("Rag:Context"));
builder.Services.Configure<GenerationOptions>(builder.Configuration.GetSection("Rag:Generation"));
builder.Services.Configure<VectorStoreOptions>(builder.Configuration.GetSection("VectorStore"));
builder.Services.Configure<PostgresVectorStoreOptions>(builder.Configuration.GetSection("VectorStore:Postgres"));

// Vector store: select provider based on configuration
var vectorStoreProvider = builder.Configuration
    .GetSection("VectorStore")
    .GetValue<VectorStoreProvider>("Provider");

if (vectorStoreProvider == VectorStoreProvider.Postgres)
{
    var connectionString = builder.Configuration["VectorStore:Postgres:ConnectionString"]
        ?? throw new InvalidOperationException("VectorStore:Postgres:ConnectionString is required when Provider is Postgres.");
    builder.Services.AddPostgresVectorStore(connectionString);
}
else
{
    builder.Services.AddSingleton<IVectorStore, InMemoryVectorStore>();
}

builder.Services.AddIngestion();
builder.Services.AddAnswering();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<TwoStageRag.Host.Components.App>()
    .AddInteractiveServerRenderMode();

app.MapGet("/healthz", () => Results.Ok(new { status = "ok", utc = DateTimeOffset.UtcNow }));

app.MapPost("/rag/ingest", async (
    IngestRequest request,
    IIngestionPipelineOrchestrator ingestionPipeline,
    CancellationToken cancellationToken) =>
{
    var response = await ingestionPipeline.IngestAsync(request, cancellationToken);
    return Results.Ok(response);
});

app.MapPost("/rag/ingest/pdf", PdfIngestionHandler.HandleAsync);

app.MapPost("/rag/answer", async (
    RagRequest request,
    IAnswerPipelineOrchestrator answerPipeline,
    CancellationToken cancellationToken) =>
{
    var response = await answerPipeline.AnswerAsync(request, cancellationToken);
    return Results.Ok(response);
});

app.Run();

static void EnsureOnnxRuntimeNativeAlias()
{
    if (!OperatingSystem.IsMacOS()) return;
    var dir = Path.Combine(AppContext.BaseDirectory, "runtimes", "osx-arm64", "native");
    var src = Path.Combine(dir, "libonnxruntime.dylib");
    var dst = Path.Combine(dir, "onnxruntime.dll");
    if (File.Exists(src) && !File.Exists(dst)) File.Copy(src, dst);
}

public partial class Program;
