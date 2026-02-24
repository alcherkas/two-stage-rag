using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Microsoft.ML.Tokenizers;
using TwoStageRag.Shared.Onnx;

namespace TwoStageRag.Ingestion.Stages.Embed;

public sealed class OnnxEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    private const int BatchSize = 32;

    private static readonly string[] OutputPatterns = ["embedding", "sentence", "pool"];

    private readonly OnnxEmbeddingOptions _options;
    private readonly ILogger<OnnxEmbeddingGenerator> _logger;
    private readonly object _tokenizerLock = new();
    private readonly Lazy<OnnxRuntimeState> _runtime;

    public OnnxEmbeddingGenerator(
        IOptions<OnnxModelOptions> options,
        ILogger<OnnxEmbeddingGenerator> logger)
    {
        _options = options.Value.Embeddings;
        _logger = logger;
        _runtime = new Lazy<OnnxRuntimeState>(CreateRuntime, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values,
        EmbeddingGenerationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);

        var runtime = _runtime.Value;
        var encoded = new List<(long[] InputIds, long[] AttentionMask, long[] TokenTypeIds)>();

        foreach (var value in values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            encoded.Add(Encode(runtime.Tokenizer, value ?? string.Empty));
        }

        var output = new GeneratedEmbeddings<Embedding<float>>();

        for (var batchStart = 0; batchStart < encoded.Count; batchStart += BatchSize)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var batchEnd = Math.Min(batchStart + BatchSize, encoded.Count);
            var batch = encoded.GetRange(batchStart, batchEnd - batchStart);
            var maxSeqLen = batch.Max(static item => item.InputIds.Length);

            using var results = runtime.Session.Run(
                OnnxSessionHelper.BuildBatchInputs(runtime, batch, maxSeqLen));

            ExtractBatchEmbeddings(runtime, results, batch, output);
        }

        return Task.FromResult(output);
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        return serviceType.IsAssignableFrom(typeof(OnnxEmbeddingGenerator)) ? this : null;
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
            throw new InvalidOperationException("Onnx:Embeddings:ModelPath is required.");
        }

        if (!File.Exists(_options.ModelPath))
        {
            throw new FileNotFoundException(
                $"Embedding ONNX model was not found: {_options.ModelPath}",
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
            "Initialized ONNX embedding model from {ModelPath} with output {OutputName}",
            _options.ModelPath,
            runtime.OutputName);

        return runtime;
    }

    private (long[] InputIds, long[] AttentionMask, long[] TokenTypeIds) Encode(BertTokenizer tokenizer, string text)
    {
        lock (_tokenizerLock)
        {
            return BertOnnxInputBuilder.EncodeSingle(tokenizer, text, _options.MaxTokens);
        }
    }

    private static void ExtractBatchEmbeddings(
        OnnxRuntimeState runtime,
        IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results,
        IReadOnlyList<(long[] InputIds, long[] AttentionMask, long[] TokenTypeIds)> batch,
        GeneratedEmbeddings<Embedding<float>> output)
    {
        var resolved = OnnxSessionHelper.ResolveOutput(runtime, results);

        switch (runtime.OutputElementType)
        {
            case TensorElementType.Float:
            {
                var tensor = resolved.AsTensor<float>();
                if (tensor is null)
                {
                    throw new InvalidOperationException("Embedding output tensor was null.");
                }

                for (var b = 0; b < batch.Count; b++)
                {
                    var embedding = ExtractSingleFromBatchFloat(tensor, b, batch[b].AttentionMask);
                    output.Add(new Embedding<float>(embedding));
                }

                break;
            }
            case TensorElementType.Float16:
            {
                var tensor = resolved.AsTensor<Half>();
                if (tensor is null)
                {
                    throw new InvalidOperationException("Embedding output tensor was null.");
                }

                for (var b = 0; b < batch.Count; b++)
                {
                    var embedding = ExtractSingleFromBatchHalf(tensor, b, batch[b].AttentionMask);
                    output.Add(new Embedding<float>(embedding));
                }

                break;
            }
            default:
                throw new NotSupportedException(
                    $"Embedding output type {runtime.OutputElementType} is not supported. Expected Float or Float16.");
        }
    }

    private static float[] ExtractSingleFromBatchFloat(Tensor<float> tensor, int batchIndex, long[] attentionMask)
    {
        // Rank 2: [batch, hidden] — direct vector per sample
        // Rank 3: [batch, seq, hidden] — mean pool per sample
        return tensor.Rank switch
        {
            2 => Normalize(ReadVector2D(tensor, batchIndex)),
            3 => Normalize(MeanPool3D(tensor, batchIndex, attentionMask)),
            _ => throw new InvalidOperationException($"Unsupported embedding tensor rank: {tensor.Rank}")
        };
    }

    private static float[] ExtractSingleFromBatchHalf(Tensor<Half> tensor, int batchIndex, long[] attentionMask)
    {
        return tensor.Rank switch
        {
            2 => Normalize(ReadVector2DHalf(tensor, batchIndex)),
            3 => Normalize(MeanPool3DHalf(tensor, batchIndex, attentionMask)),
            _ => throw new InvalidOperationException($"Unsupported embedding tensor rank: {tensor.Rank}")
        };
    }

    private static float[] ReadVector2D(Tensor<float> tensor, int batchIndex)
    {
        var hidden = tensor.Dimensions[1];
        var vector = new float[hidden];
        for (var i = 0; i < hidden; i++)
        {
            vector[i] = tensor[batchIndex, i];
        }

        return vector;
    }

    private static float[] ReadVector2DHalf(Tensor<Half> tensor, int batchIndex)
    {
        var hidden = tensor.Dimensions[1];
        var vector = new float[hidden];
        for (var i = 0; i < hidden; i++)
        {
            vector[i] = (float)tensor[batchIndex, i];
        }

        return vector;
    }

    private static float[] MeanPool3D(Tensor<float> tensor, int batchIndex, long[] attentionMask)
    {
        var seqLen = tensor.Dimensions[1];
        var hidden = tensor.Dimensions[2];
        var vector = new float[hidden];
        var count = 0f;

        for (var token = 0; token < seqLen && token < attentionMask.Length; token++)
        {
            if (attentionMask[token] == 0)
            {
                continue;
            }

            count += 1f;
            for (var d = 0; d < hidden; d++)
            {
                vector[d] += tensor[batchIndex, token, d];
            }
        }

        if (count > 0)
        {
            for (var d = 0; d < hidden; d++)
            {
                vector[d] /= count;
            }
        }

        return vector;
    }

    private static float[] MeanPool3DHalf(Tensor<Half> tensor, int batchIndex, long[] attentionMask)
    {
        var seqLen = tensor.Dimensions[1];
        var hidden = tensor.Dimensions[2];
        var vector = new float[hidden];
        var count = 0f;

        for (var token = 0; token < seqLen && token < attentionMask.Length; token++)
        {
            if (attentionMask[token] == 0)
            {
                continue;
            }

            count += 1f;
            for (var d = 0; d < hidden; d++)
            {
                vector[d] += (float)tensor[batchIndex, token, d];
            }
        }

        if (count > 0)
        {
            for (var d = 0; d < hidden; d++)
            {
                vector[d] /= count;
            }
        }

        return vector;
    }

    private static float[] Normalize(float[] vector)
    {
        var sumSquares = 0f;
        for (var i = 0; i < vector.Length; i++)
        {
            sumSquares += vector[i] * vector[i];
        }

        if (sumSquares <= 0f)
        {
            return vector;
        }

        var norm = (float)Math.Sqrt(sumSquares);
        for (var i = 0; i < vector.Length; i++)
        {
            vector[i] /= norm;
        }

        return vector;
    }
}
