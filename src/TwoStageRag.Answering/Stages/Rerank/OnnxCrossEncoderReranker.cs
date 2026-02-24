using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Microsoft.ML.Tokenizers;
using TwoStageRag.Shared.Models;
using TwoStageRag.Shared.Onnx;

namespace TwoStageRag.Answering.Stages.Rerank;

public sealed class OnnxCrossEncoderReranker : IReranker, IDisposable
{
    private static readonly string[] OutputPatterns = ["logit", "score"];

    private readonly OnnxRerankerOptions _options;
    private readonly ILogger<OnnxCrossEncoderReranker> _logger;
    private readonly object _tokenizerLock = new();
    private readonly Lazy<OnnxRuntimeState> _runtime;

    public OnnxCrossEncoderReranker(
        IOptions<OnnxModelOptions> options,
        ILogger<OnnxCrossEncoderReranker> logger)
    {
        _options = options.Value.Reranker;
        _logger = logger;
        _runtime = new Lazy<OnnxRuntimeState>(CreateRuntime, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public Task<IReadOnlyList<RerankedChunk>> RerankAsync(
        string query,
        IReadOnlyList<RetrievedChunk> candidates,
        int topN,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(candidates);

        if (candidates.Count == 0)
        {
            return Task.FromResult<IReadOnlyList<RerankedChunk>>(Array.Empty<RerankedChunk>());
        }

        var runtime = _runtime.Value;
        var reranked = new List<RerankedChunk>(candidates.Count);

        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var (inputIds, attentionMask, tokenTypeIds) = EncodePair(
                runtime.Tokenizer,
                query,
                candidate.Chunk.Text);

            using var results = runtime.Session.Run(
                OnnxSessionHelper.BuildInputs(runtime, inputIds, attentionMask, tokenTypeIds));
            var score = ExtractScore(runtime, results, _options.PositiveLogitIndex);

            reranked.Add(new RerankedChunk(candidate, score));
        }

        var ordered = reranked
            .OrderByDescending(static item => item.RerankScore)
            .Take(Math.Max(1, topN))
            .ToArray();

        return Task.FromResult<IReadOnlyList<RerankedChunk>>(ordered);
    }

    public void Dispose()
    {
        if (_runtime.IsValueCreated)
        {
            _runtime.Value.Dispose();
        }
    }

    private OnnxRuntimeState CreateRuntime()
    {
        if (string.IsNullOrWhiteSpace(_options.ModelPath))
        {
            throw new InvalidOperationException("Onnx:Reranker:ModelPath is required.");
        }

        if (!File.Exists(_options.ModelPath))
        {
            throw new FileNotFoundException(
                $"Reranker ONNX model was not found: {_options.ModelPath}",
                _options.ModelPath);
        }

        var runtime = OnnxSessionHelper.CreateRuntimeState(
            _options.ModelPath,
            _options.VocabPath,
            _options.LowerCaseBeforeTokenization,
            _options.InputIdsName,
            _options.AttentionMaskName,
            _options.TokenTypeIdsName,
            _options.OutputName,
            OutputPatterns);

        _logger.LogInformation(
            "Initialized ONNX reranker model from {ModelPath} with output {OutputName}",
            _options.ModelPath,
            runtime.OutputName);

        return runtime;
    }

    private (long[] InputIds, long[] AttentionMask, long[] TokenTypeIds) EncodePair(
        BertTokenizer tokenizer,
        string query,
        string chunk)
    {
        lock (_tokenizerLock)
        {
            return BertOnnxInputBuilder.EncodePair(tokenizer, query, chunk, _options.MaxTokens);
        }
    }

    private static float ExtractScore(
        OnnxRuntimeState runtime,
        IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results,
        int positiveLogitIndex)
    {
        var output = OnnxSessionHelper.ResolveOutput(runtime, results);

        return runtime.OutputElementType switch
        {
            TensorElementType.Float => ScoreFromFloatTensor(output.AsTensor<float>(), positiveLogitIndex),
            TensorElementType.Float16 => ScoreFromHalfTensor(output.AsTensor<Half>(), positiveLogitIndex),
            _ => throw new NotSupportedException(
                $"Reranker output type {runtime.OutputElementType} is not supported. Expected Float or Float16.")
        };
    }

    private static float ScoreFromFloatTensor(Tensor<float>? tensor, int positiveLogitIndex)
    {
        if (tensor is null)
        {
            throw new InvalidOperationException("Reranker output tensor was null.");
        }

        var values = tensor.ToArray();
        return ScoreFromLogits(values, positiveLogitIndex);
    }

    private static float ScoreFromHalfTensor(Tensor<Half>? tensor, int positiveLogitIndex)
    {
        if (tensor is null)
        {
            throw new InvalidOperationException("Reranker output tensor was null.");
        }

        var values = tensor.ToArray().Select(static value => (float)value).ToArray();
        return ScoreFromLogits(values, positiveLogitIndex);
    }

    private static float ScoreFromLogits(float[] logits, int positiveLogitIndex)
    {
        if (logits.Length == 0)
        {
            return 0f;
        }

        // Single-logit cross-encoders (e.g. ms-marco-MiniLM): apply sigmoid
        if (logits.Length == 1)
        {
            return 1f / (1f + MathF.Exp(-logits[0]));
        }

        var index = Math.Clamp(positiveLogitIndex, 0, logits.Length - 1);
        var max = logits.Max();
        var exps = logits.Select(value => MathF.Exp(value - max)).ToArray();
        var sum = exps.Sum();
        if (sum <= 0)
        {
            return logits[index];
        }

        return exps[index] / sum;
    }
}
