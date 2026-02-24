namespace TwoStageRag.Ingestion.Configuration;

public sealed class ChunkingOptions
{
    public int SizeTokens { get; set; } = 450;

    public int OverlapTokens { get; set; } = 90;
}
