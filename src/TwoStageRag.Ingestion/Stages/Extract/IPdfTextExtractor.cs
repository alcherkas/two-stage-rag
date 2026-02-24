using TwoStageRag.Ingestion.Stages.Extract;

namespace TwoStageRag.Ingestion.Stages.Extract;

public interface IPdfTextExtractor
{
    Task<IReadOnlyList<ExtractedPdfPage>> ExtractAsync(Stream pdfStream, CancellationToken cancellationToken);
}
