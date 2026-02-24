namespace TwoStageRag.Shared.Onnx;

public sealed class OnnxModelOptions
{
    public OnnxEmbeddingOptions Embeddings { get; set; } = new();

    public OnnxRerankerOptions Reranker { get; set; } = new();

    public OnnxGenerationOptions Generation { get; set; } = new();
}

public sealed class OnnxEmbeddingOptions
{
    public string ModelPath { get; set; } = "models/embeddings/model.onnx";

    public string VocabPath { get; set; } = "models/embeddings/vocab.txt";

    public string InputIdsName { get; set; } = "input_ids";

    public string AttentionMaskName { get; set; } = "attention_mask";

    public string TokenTypeIdsName { get; set; } = "token_type_ids";

    public string OutputName { get; set; } = "";

    public int MaxTokens { get; set; } = 512;

    public bool LowerCaseBeforeTokenization { get; set; } = true;
}

public sealed class OnnxRerankerOptions
{
    public string ModelPath { get; set; } = "models/reranker/model.onnx";

    public string VocabPath { get; set; } = "models/reranker/vocab.txt";

    public string InputIdsName { get; set; } = "input_ids";

    public string AttentionMaskName { get; set; } = "attention_mask";

    public string TokenTypeIdsName { get; set; } = "token_type_ids";

    public string OutputName { get; set; } = "";

    public int MaxTokens { get; set; } = 512;

    public int PositiveLogitIndex { get; set; } = 1;

    public bool LowerCaseBeforeTokenization { get; set; } = true;
}

public sealed class OnnxGenerationOptions
{
    public string ModelPath { get; set; } = "models/generation";

    public bool EnableCaching { get; set; } = false;

    public bool UseRawPromptFormatter { get; set; } = true;

    public List<string> StopSequences { get; set; } = new();
}
