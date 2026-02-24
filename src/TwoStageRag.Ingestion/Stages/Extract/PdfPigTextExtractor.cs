using UglyToad.PdfPig;
using TwoStageRag.Ingestion.Configuration;
using Microsoft.Extensions.Options;

namespace TwoStageRag.Ingestion.Stages.Extract;

public sealed class PdfPigTextExtractor(IOptions<PdfIngestionOptions> options) : IPdfTextExtractor
{
    private readonly PdfIngestionOptions _options = options.Value;

    public Task<IReadOnlyList<ExtractedPdfPage>> ExtractAsync(Stream pdfStream, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pdfStream);

        if (pdfStream.CanSeek)
        {
            pdfStream.Position = 0;
        }

        try
        {
            using var document = PdfDocument.Open(pdfStream);
            var pages = new List<ExtractedPdfPage>();

            foreach (var page in document.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (pages.Count >= Math.Max(1, _options.MaxPages))
                {
                    break;
                }

                var text = page.Text ?? string.Empty;
                pages.Add(new ExtractedPdfPage(
                    PageNumber: page.Number,
                    Text: text,
                    CharacterCount: text.Length));
            }

            return Task.FromResult<IReadOnlyList<ExtractedPdfPage>>(pages);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException("Failed to extract text from PDF.", exception);
        }
    }
}
