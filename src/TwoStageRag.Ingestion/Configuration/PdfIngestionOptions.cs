namespace TwoStageRag.Ingestion.Configuration;

public sealed class PdfIngestionOptions
{
    public int MaxFileSizeMb { get; set; } = 25;

    public int MaxPages { get; set; } = 500;

    public int MinExtractedCharsPerDocument { get; set; } = 20;

    public List<string> AllowedContentTypes { get; set; } = new()
    {
        "application/pdf"
    };
}
