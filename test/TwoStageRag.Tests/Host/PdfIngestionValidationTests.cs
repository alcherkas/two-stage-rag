using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace TwoStageRag.Tests.Host;

public sealed class PdfIngestionValidationTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public PdfIngestionValidationTests()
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
    public async Task PdfUpload_NoFile_Returns400()
    {
        var form = new MultipartFormDataContent();
        form.Add(new StringContent("src.pdf"), "source");

        var response = await _client.PostAsync("/rag/ingest/pdf", form);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PdfUpload_EmptyFile_Returns400()
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Array.Empty<byte>());
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("application/pdf");
        form.Add(fileContent, "file", "empty.pdf");

        var response = await _client.PostAsync("/rag/ingest/pdf", form);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PdfUpload_WrongExtensionAndContentType_Returns400()
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(new byte[] { 1, 2, 3 });
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/plain");
        form.Add(fileContent, "file", "readme.txt");

        var response = await _client.PostAsync("/rag/ingest/pdf", form);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PdfUpload_NonFormContentType_Returns400()
    {
        var jsonContent = new StringContent("{}", Encoding.UTF8, "application/json");
        var response = await _client.PostAsync("/rag/ingest/pdf", jsonContent);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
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
