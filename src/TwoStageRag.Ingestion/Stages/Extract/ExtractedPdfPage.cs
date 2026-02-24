namespace TwoStageRag.Ingestion.Stages.Extract;

public sealed record ExtractedPdfPage(
    int PageNumber,
    string Text,
    int CharacterCount);
