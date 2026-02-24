namespace TwoStageRag.Answering.Configuration;

public sealed class RetrievalOptions
{
    public int TopK { get; set; } = 60;
}

public sealed class RerankOptions
{
    public int TopN { get; set; } = 8;

    public float MinScoreThreshold { get; set; } = 0.35f;
}

public sealed class ContextOptions
{
    public int MaxTokens { get; set; } = 2800;
}

public sealed class GenerationOptions
{
    public string SystemInstructions { get; set; } =
        "Answer only from provided context. Cite sources as [doc_id:section]. If insufficient evidence, say so.";
}
