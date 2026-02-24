using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TwoStageRag.Ingestion.Orchestration;
using TwoStageRag.Shared.Models;
using TwoStageRag.Shared;
using Xunit.Abstractions;

namespace TwoStageRag.Tests.Host;

public sealed class PdfIngestionApiE2eTests
{
    private readonly ITestOutputHelper _output;

    public PdfIngestionApiE2eTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task IngestPdf_ProcessesGeneratedPdf_AndStoresPageChunks()
    {
        const string expectedDocId = "pdf-e2e-1";
        const string expectedSource = "kb/generated.pdf";

        EnsureOnnxRuntimeNativeAlias();

        var repoRoot = ResolveRepositoryRoot();
        _output.WriteLine($"Repository root: {repoRoot}");
        await using var factory = new PdfApiE2eFactory(repoRoot);
        var client = factory.CreateClient();

        var pdfBytes = TestPdfFactory.CreateSinglePagePdf("Hello PDF world from API E2E.");
        using var form = CreatePdfFormData(pdfBytes);

        var response = await client.PostAsync("/rag/ingest/pdf", form);
        var responseBody = await response.Content.ReadAsStringAsync();
        _output.WriteLine($"HTTP {(int)response.StatusCode} {response.StatusCode}");
        _output.WriteLine("Response body:");
        _output.WriteLine(responseBody);

        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Expected 200 OK but got {(int)response.StatusCode} {response.StatusCode}. Body: {responseBody}");

        var payload = JsonSerializer.Deserialize<IngestResponse>(responseBody, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.NotNull(payload);
        Assert.Equal(1, payload.DocumentsProcessed);
        Assert.True(payload.ChunksUpserted > 0);
        Assert.Equal(payload.ChunksUpserted, payload.TotalChunksInStore);

        var vectorStore = factory.Services.GetRequiredService<IVectorStore>();
        var indexed = await vectorStore.SearchAsync(
            queryVector: new[] { 1f, 2f, 3f },
            topK: 10,
            filter: null,
            cancellationToken: CancellationToken.None);
        var filteredBySource = await vectorStore.SearchAsync(
            queryVector: new[] { 1f, 2f, 3f },
            topK: 10,
            filter: new FilterSpec(Sources: new[] { expectedSource }),
            cancellationToken: CancellationToken.None);
        var filteredByTag = await vectorStore.SearchAsync(
            queryVector: new[] { 1f, 2f, 3f },
            topK: 10,
            filter: new FilterSpec(Tags: new[] { "gamma" }),
            cancellationToken: CancellationToken.None);
        var filteredByMissingTag = await vectorStore.SearchAsync(
            queryVector: new[] { 1f, 2f, 3f },
            topK: 10,
            filter: new FilterSpec(Tags: new[] { "not-present" }),
            cancellationToken: CancellationToken.None);

        Assert.NotEmpty(indexed);
        Assert.NotEmpty(filteredBySource);
        Assert.NotEmpty(filteredByTag);
        Assert.Empty(filteredByMissingTag);

        var indexedChunk = indexed.FirstOrDefault(chunk => chunk.Chunk.DocId == expectedDocId);
        Assert.NotNull(indexedChunk);
        _output.WriteLine($"Indexed chunk id: {indexedChunk.Chunk.ChunkId}");
        _output.WriteLine($"Indexed section: {indexedChunk.Chunk.Section}");
        _output.WriteLine($"Indexed tags: {string.Join(", ", indexedChunk.Chunk.Tags)}");
        _output.WriteLine($"Indexed token count: {indexedChunk.Chunk.TokenCount}");

        Assert.Equal(expectedDocId, indexedChunk.Chunk.DocId);
        Assert.Equal(expectedSource, indexedChunk.Chunk.Source);
        Assert.StartsWith("Page 1", indexedChunk.Chunk.Section, StringComparison.Ordinal);
        Assert.Contains("Hello PDF world", indexedChunk.Chunk.Text, StringComparison.OrdinalIgnoreCase);
        Assert.True(indexedChunk.Chunk.TokenCount > 0);
        Assert.Contains("alpha", indexedChunk.Chunk.Tags, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("beta", indexedChunk.Chunk.Tags, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("gamma", indexedChunk.Chunk.Tags, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(3, indexedChunk.Chunk.Tags.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    private static MultipartFormDataContent CreatePdfFormData(byte[] pdfBytes)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(pdfBytes);
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("application/pdf");
        form.Add(fileContent, "file", "generated-test.pdf");
        form.Add(new StringContent("kb/generated.pdf"), "source");
        form.Add(new StringContent("  pdf-e2e-1  "), "docId");
        form.Add(new StringContent("alpha,beta"), "tags");
        form.Add(new StringContent("gamma"), "tags");
        form.Add(new StringContent("Alpha"), "tags");
        return form;
    }

    private static string ResolveRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var marker = Path.Combine(current.FullName, "models", "embeddings", "model.onnx");
            if (File.Exists(marker))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root containing models/embeddings/model.onnx.");
    }

    private static void EnsureOnnxRuntimeNativeAlias()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        var nativeDirectory = Path.Combine(AppContext.BaseDirectory, "runtimes", "osx-arm64", "native");
        var sourcePath = Path.Combine(nativeDirectory, "libonnxruntime.dylib");
        var targetPath = Path.Combine(nativeDirectory, "onnxruntime.dll");

        if (!File.Exists(sourcePath) || File.Exists(targetPath))
        {
            return;
        }

        File.Copy(sourcePath, targetPath);
    }

    private sealed class PdfApiE2eFactory(string repositoryRoot) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureAppConfiguration((_, configurationBuilder) =>
            {
                configurationBuilder.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Onnx:Embeddings:ModelPath"] = Path.Combine(repositoryRoot, "models", "embeddings", "model.onnx"),
                    ["Onnx:Embeddings:VocabPath"] = Path.Combine(repositoryRoot, "models", "embeddings", "vocab.txt"),
                    ["Onnx:Reranker:ModelPath"] = Path.Combine(repositoryRoot, "models", "reranker", "model.onnx"),
                    ["Onnx:Reranker:VocabPath"] = Path.Combine(repositoryRoot, "models", "reranker", "vocab.txt"),
                    ["Onnx:Generation:ModelPath"] = Path.Combine(
                        repositoryRoot,
                        "models",
                        "generation",
                        "cpu_and_mobile",
                        "cpu-int4-awq-block-128-acc-level-4")
                });
            });
        }
    }

    private static class TestPdfFactory
    {
        public static byte[] CreateSinglePagePdf(string text)
        {
            var escapedText = EscapePdfText(text);
            var streamContent = $"BT\n/F1 18 Tf\n72 720 Td\n({escapedText}) Tj\nET\n";
            var streamLength = Encoding.ASCII.GetByteCount(streamContent);

            var objects = new[]
            {
                "<< /Type /Catalog /Pages 2 0 R >>",
                "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>",
                $"<< /Length {streamLength} >>\nstream\n{streamContent}endstream",
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"
            };

            using var stream = new MemoryStream();
            WriteAscii(stream, "%PDF-1.4\n");

            var offsets = new List<long>(capacity: objects.Length + 1) { 0 };
            for (var i = 0; i < objects.Length; i++)
            {
                offsets.Add(stream.Position);
                WriteAscii(stream, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
            }

            var xrefOffset = stream.Position;
            WriteAscii(stream, $"xref\n0 {objects.Length + 1}\n");
            WriteAscii(stream, "0000000000 65535 f \n");
            for (var i = 1; i <= objects.Length; i++)
            {
                WriteAscii(stream, $"{offsets[i]:0000000000} 00000 n \n");
            }

            WriteAscii(stream, $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");
            return stream.ToArray();
        }

        private static string EscapePdfText(string input)
        {
            return input
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("(", "\\(", StringComparison.Ordinal)
                .Replace(")", "\\)", StringComparison.Ordinal);
        }

        private static void WriteAscii(Stream stream, string value)
        {
            var bytes = Encoding.ASCII.GetBytes(value);
            stream.Write(bytes, 0, bytes.Length);
        }
    }
}
