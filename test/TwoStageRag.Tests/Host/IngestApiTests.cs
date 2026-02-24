using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using TwoStageRag.Ingestion.Orchestration;

namespace TwoStageRag.Tests.Host;

public sealed class IngestApiTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public IngestApiTests()
    {
        EnsureOnnxRuntimeNativeAlias();
        var repoRoot = ResolveRepositoryRoot();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Onnx:Embeddings:ModelPath"] = Path.Combine(repoRoot, "models", "embeddings", "model.onnx"),
                    ["Onnx:Embeddings:VocabPath"] = Path.Combine(repoRoot, "models", "embeddings", "vocab.txt"),
                    ["Onnx:Reranker:ModelPath"] = Path.Combine(repoRoot, "models", "reranker", "model.onnx"),
                    ["Onnx:Reranker:VocabPath"] = Path.Combine(repoRoot, "models", "reranker", "vocab.txt"),
                    ["Onnx:Generation:ModelPath"] = Path.Combine(
                        repoRoot, "models", "generation", "cpu_and_mobile", "cpu-int4-awq-block-128-acc-level-4"),
                });
            });
        });

        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task IngestJson_HappyPath_ReturnsChunkCount()
    {
        var request = new IngestRequest(new[]
        {
            new IngestDocument("d1", "src.md", "Section 1", "Hello world from JSON ingest test"),
        });

        var response = await _client.PostAsJsonAsync("/rag/ingest", request);
        var body = await response.Content.ReadFromJsonAsync<IngestResponse>(
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.Equal(1, body.DocumentsProcessed);
        Assert.True(body.ChunksUpserted > 0);
    }

    [Fact]
    public async Task IngestJson_EmptyDocuments_ReturnsZero()
    {
        var request = new IngestRequest(Array.Empty<IngestDocument>());

        var response = await _client.PostAsJsonAsync("/rag/ingest", request);
        var body = await response.Content.ReadFromJsonAsync<IngestResponse>(
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.Equal(0, body.DocumentsProcessed);
        Assert.Equal(0, body.ChunksUpserted);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static string ResolveRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "models", "embeddings", "model.onnx")))
                return current.FullName;
            current = current.Parent;
        }
        throw new DirectoryNotFoundException("Cannot find repo root with ONNX models.");
    }

    private static void EnsureOnnxRuntimeNativeAlias()
    {
        if (!OperatingSystem.IsMacOS()) return;
        var dir = Path.Combine(AppContext.BaseDirectory, "runtimes", "osx-arm64", "native");
        var src = Path.Combine(dir, "libonnxruntime.dylib");
        var dst = Path.Combine(dir, "onnxruntime.dll");
        if (File.Exists(src) && !File.Exists(dst)) File.Copy(src, dst);
    }
}
