using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using TwoStageRag.Ingestion.Configuration;
using TwoStageRag.Ingestion.Orchestration;
using TwoStageRag.Ingestion.Stages.Extract;

namespace TwoStageRag.Host.Handlers;

internal static class PdfIngestionHandler
{
    public static async Task<IResult> HandleAsync(
        HttpRequest request,
        IPdfTextExtractor pdfTextExtractor,
        IIngestionPipelineOrchestrator ingestionPipeline,
        IOptions<PdfIngestionOptions> pdfOptionsAccessor,
        ILogger<Program> logger,
        CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
        {
            return Results.Problem(
                title: "Invalid PDF upload.",
                detail: "Request content type must be multipart/form-data.",
                statusCode: StatusCodes.Status400BadRequest,
                type: "https://httpstatuses.com/400");
        }

        var form = await request.ReadFormAsync(cancellationToken);
        var file = form.Files.GetFile("file");
        if (file is null)
        {
            return Results.Problem(
                title: "Invalid PDF upload.",
                detail: "Form field 'file' is required.",
                statusCode: StatusCodes.Status400BadRequest,
                type: "https://httpstatuses.com/400");
        }

        var source = form.TryGetValue("source", out var sourceValue)
            ? sourceValue.ToString()
            : null;
        var docId = form.TryGetValue("docId", out var docIdValue)
            ? docIdValue.ToString()
            : null;
        var tags = form.TryGetValue("tags", out var tagsValue)
            ? tagsValue.ToArray()
            : null;

        var startedAt = Stopwatch.StartNew();
        var options = pdfOptionsAccessor.Value;

        if (file.Length <= 0)
        {
            return Results.Problem(
                title: "Invalid PDF upload.",
                detail: "The uploaded file is empty.",
                statusCode: StatusCodes.Status400BadRequest,
                type: "https://httpstatuses.com/400");
        }

        var maxFileBytes = Math.Max(1, options.MaxFileSizeMb) * 1024L * 1024L;
        if (file.Length > maxFileBytes)
        {
            return Results.Problem(
                title: "PDF too large.",
                detail: $"Maximum allowed size is {Math.Max(1, options.MaxFileSizeMb)} MB.",
                statusCode: StatusCodes.Status413PayloadTooLarge,
                type: "https://httpstatuses.com/413");
        }

        if (!IsPdfUpload(file, options))
        {
            return Results.Problem(
                title: "Invalid file type.",
                detail: "Only PDF files are supported.",
                statusCode: StatusCodes.Status400BadRequest,
                type: "https://httpstatuses.com/400");
        }

        byte[] fileBytes;
        await using (var readStream = file.OpenReadStream())
        await using (var memory = new MemoryStream())
        {
            await readStream.CopyToAsync(memory, cancellationToken);
            fileBytes = memory.ToArray();
        }

        var resolvedDocId = ResolveDocId(docId, fileBytes);
        var resolvedSource = string.IsNullOrWhiteSpace(source)
            ? Path.GetFileName(file.FileName)
            : source.Trim();
        var normalizedTags = NormalizeTags(tags);

        IReadOnlyList<ExtractedPdfPage> extractedPages;
        try
        {
            await using var extractionStream = new MemoryStream(fileBytes, writable: false);
            extractedPages = await pdfTextExtractor.ExtractAsync(extractionStream, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed extracting text from uploaded PDF {FileName}", file.FileName);
            return Results.Problem(
                title: "PDF extraction failed.",
                detail: "Could not extract text from the uploaded PDF.",
                statusCode: StatusCodes.Status500InternalServerError,
                type: "https://httpstatuses.com/500");
        }

        if (extractedPages.Count > Math.Max(1, options.MaxPages))
        {
            return Results.Problem(
                title: "PDF exceeds page limit.",
                detail: $"Maximum allowed pages is {Math.Max(1, options.MaxPages)}.",
                statusCode: StatusCodes.Status422UnprocessableEntity,
                type: "https://httpstatuses.com/422");
        }

        var pagesWithText = extractedPages
            .Where(static page => !string.IsNullOrWhiteSpace(page.Text))
            .ToArray();
        var extractedChars = pagesWithText.Sum(static page => page.CharacterCount);
        var minChars = Math.Max(0, options.MinExtractedCharsPerDocument);

        if (pagesWithText.Length == 0 || extractedChars < minChars)
        {
            return Results.Problem(
                title: "No extractable PDF text.",
                detail: "PDF contains no extractable text (OCR is not enabled in this version).",
                statusCode: StatusCodes.Status422UnprocessableEntity,
                type: "https://httpstatuses.com/422");
        }

        var documents = pagesWithText
            .Select(page => new IngestDocument(
                DocId: resolvedDocId,
                Source: resolvedSource,
                Section: $"Page {page.PageNumber}",
                Text: page.Text,
                Tags: normalizedTags))
            .ToArray();

        var response = await ingestionPipeline.IngestAsync(new IngestRequest(documents), cancellationToken);

        logger.LogInformation(
            "Ingested PDF {FileName} ({SizeBytes} bytes, pages={PageCount}, extractedChars={ExtractedChars}, docId={DocId}) in {ElapsedMs} ms",
            file.FileName,
            file.Length,
            pagesWithText.Length,
            extractedChars,
            resolvedDocId,
            startedAt.ElapsedMilliseconds);

        return Results.Ok(response);
    }

    private static bool IsPdfUpload(IFormFile file, PdfIngestionOptions options)
    {
        var extension = Path.GetExtension(file.FileName);
        var extensionLooksPdf = string.Equals(extension, ".pdf", StringComparison.OrdinalIgnoreCase);

        var contentTypeLooksPdf = options.AllowedContentTypes.Any(type =>
            string.Equals(type, file.ContentType, StringComparison.OrdinalIgnoreCase));

        return extensionLooksPdf || contentTypeLooksPdf;
    }

    private static string ResolveDocId(string? docId, byte[] fileBytes)
    {
        if (!string.IsNullOrWhiteSpace(docId))
        {
            return docId.Trim();
        }

        var hash = Convert.ToHexString(SHA256.HashData(fileBytes)).ToLowerInvariant();
        return $"pdf:{hash}";
    }

    private static IReadOnlyList<string>? NormalizeTags(string?[]? tags)
    {
        if (tags is null || tags.Length == 0)
        {
            return null;
        }

        var normalized = tags
            .SelectMany(tag => (tag ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return normalized.Length == 0
            ? null
            : normalized;
    }
}
