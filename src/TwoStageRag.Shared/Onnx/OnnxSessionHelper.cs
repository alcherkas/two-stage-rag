using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Microsoft.ML.Tokenizers;


namespace TwoStageRag.Shared.Onnx;

internal sealed record OnnxInputBinding(string Name, TensorElementType ElementType);

internal sealed class OnnxRuntimeState : IDisposable
{
    public OnnxRuntimeState(
        InferenceSession session,
        BertTokenizer tokenizer,
        OnnxInputBinding inputIds,
        OnnxInputBinding? attentionMask,
        OnnxInputBinding? tokenTypeIds,
        string outputName)
    {
        Session = session;
        Tokenizer = tokenizer;
        InputIds = inputIds;
        AttentionMask = attentionMask;
        TokenTypeIds = tokenTypeIds;
        OutputName = outputName;
        OutputElementType = session.OutputMetadata[outputName].ElementDataType;
    }

    public InferenceSession Session { get; }

    public BertTokenizer Tokenizer { get; }

    public OnnxInputBinding InputIds { get; }

    public OnnxInputBinding? AttentionMask { get; }

    public OnnxInputBinding? TokenTypeIds { get; }

    public string OutputName { get; }

    public TensorElementType OutputElementType { get; }

    public void Dispose()
    {
        Session.Dispose();
    }
}

internal static class OnnxSessionHelper
{
    public static OnnxRuntimeState CreateRuntimeState(
        string modelPath,
        string vocabPath,
        bool lowerCase,
        string inputIdsName,
        string attentionMaskName,
        string tokenTypeIdsName,
        string outputName,
        string[] preferredOutputPatterns)
    {
        var sessionOptions = new Microsoft.ML.OnnxRuntime.SessionOptions
        {
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
        };

        var session = new InferenceSession(modelPath, sessionOptions);
        var tokenizer = BertOnnxInputBuilder.CreateTokenizer(vocabPath, lowerCase);

        var inputIds = ResolveRequiredInput(session, inputIdsName);
        var attentionMask = ResolveOptionalInput(session, attentionMaskName, "mask");
        var tokenTypeIds = ResolveOptionalInput(session, tokenTypeIdsName, "token_type");
        var resolvedOutput = ResolveOutputName(session, outputName, preferredOutputPatterns);

        return new OnnxRuntimeState(session, tokenizer, inputIds, attentionMask, tokenTypeIds, resolvedOutput);
    }

    public static List<NamedOnnxValue> BuildInputs(
        OnnxRuntimeState runtime,
        long[] inputIds,
        long[] attentionMask,
        long[] tokenTypeIds)
    {
        var inputs = new List<NamedOnnxValue>
        {
            CreateTensorInput(runtime.InputIds, inputIds)
        };

        if (runtime.AttentionMask is not null)
        {
            inputs.Add(CreateTensorInput(runtime.AttentionMask, attentionMask));
        }

        if (runtime.TokenTypeIds is not null)
        {
            inputs.Add(CreateTensorInput(runtime.TokenTypeIds, tokenTypeIds));
        }

        return inputs;
    }

    public static DisposableNamedOnnxValue ResolveOutput(
        OnnxRuntimeState runtime,
        IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results)
    {
        return results.FirstOrDefault(value =>
                   string.Equals(value.Name, runtime.OutputName, StringComparison.Ordinal))
               ?? results.First();
    }

    public static List<NamedOnnxValue> BuildBatchInputs(
        OnnxRuntimeState runtime,
        IReadOnlyList<(long[] InputIds, long[] AttentionMask, long[] TokenTypeIds)> batch,
        int maxSeqLen)
    {
        var batchSize = batch.Count;
        var inputs = new List<NamedOnnxValue>
        {
            CreateBatchTensorInput(runtime.InputIds, batch, maxSeqLen, static item => item.InputIds)
        };

        if (runtime.AttentionMask is not null)
        {
            inputs.Add(CreateBatchTensorInput(runtime.AttentionMask, batch, maxSeqLen, static item => item.AttentionMask));
        }

        if (runtime.TokenTypeIds is not null)
        {
            inputs.Add(CreateBatchTensorInput(runtime.TokenTypeIds, batch, maxSeqLen, static item => item.TokenTypeIds));
        }

        return inputs;
    }

    private static NamedOnnxValue CreateTensorInput(OnnxInputBinding binding, long[] values)
    {
        var shape = new[] { 1, values.Length };

        return binding.ElementType switch
        {
            TensorElementType.Int64 => NamedOnnxValue.CreateFromTensor(
                binding.Name,
                new DenseTensor<long>(values, shape)),

            TensorElementType.Int32 => NamedOnnxValue.CreateFromTensor(
                binding.Name,
                new DenseTensor<int>(values.Select(static value => (int)value).ToArray(), shape)),

            _ => throw new NotSupportedException(
                $"Input {binding.Name} expects unsupported tensor type: {binding.ElementType}")
        };
    }

    private static NamedOnnxValue CreateBatchTensorInput(
        OnnxInputBinding binding,
        IReadOnlyList<(long[] InputIds, long[] AttentionMask, long[] TokenTypeIds)> batch,
        int maxSeqLen,
        Func<(long[] InputIds, long[] AttentionMask, long[] TokenTypeIds), long[]> selector)
    {
        var batchSize = batch.Count;
        var shape = new[] { batchSize, maxSeqLen };

        return binding.ElementType switch
        {
            TensorElementType.Int64 => NamedOnnxValue.CreateFromTensor(
                binding.Name,
                FillBatchTensor<long>(batch, maxSeqLen, selector, static (src, i) => i < src.Length ? src[i] : 0L)),

            TensorElementType.Int32 => NamedOnnxValue.CreateFromTensor(
                binding.Name,
                FillBatchTensor<int>(batch, maxSeqLen, selector, static (src, i) => i < src.Length ? (int)src[i] : 0)),

            _ => throw new NotSupportedException(
                $"Input {binding.Name} expects unsupported tensor type: {binding.ElementType}")
        };
    }

    private static DenseTensor<T> FillBatchTensor<T>(
        IReadOnlyList<(long[] InputIds, long[] AttentionMask, long[] TokenTypeIds)> batch,
        int maxSeqLen,
        Func<(long[] InputIds, long[] AttentionMask, long[] TokenTypeIds), long[]> selector,
        Func<long[], int, T> convert)
    {
        var batchSize = batch.Count;
        var data = new T[batchSize * maxSeqLen];

        for (var b = 0; b < batchSize; b++)
        {
            var src = selector(batch[b]);
            var offset = b * maxSeqLen;
            for (var i = 0; i < maxSeqLen; i++)
            {
                data[offset + i] = convert(src, i);
            }
        }

        return new DenseTensor<T>(data, [batchSize, maxSeqLen]);
    }

    private static OnnxInputBinding ResolveRequiredInput(InferenceSession session, string preferredName)
    {
        if (!string.IsNullOrWhiteSpace(preferredName) &&
            session.InputMetadata.TryGetValue(preferredName, out var preferred))
        {
            return new OnnxInputBinding(preferredName, preferred.ElementDataType);
        }

        var first = session.InputMetadata.FirstOrDefault();
        if (first.Key is null)
        {
            throw new InvalidOperationException("ONNX model has no inputs.");
        }

        return new OnnxInputBinding(first.Key, first.Value.ElementDataType);
    }

    private static OnnxInputBinding? ResolveOptionalInput(
        InferenceSession session,
        string preferredName,
        string contains)
    {
        if (!string.IsNullOrWhiteSpace(preferredName) &&
            session.InputMetadata.TryGetValue(preferredName, out var preferred))
        {
            return new OnnxInputBinding(preferredName, preferred.ElementDataType);
        }

        var detected = session.InputMetadata
            .FirstOrDefault(entry => entry.Key.Contains(contains, StringComparison.OrdinalIgnoreCase));

        return detected.Key is null
            ? null
            : new OnnxInputBinding(detected.Key, detected.Value.ElementDataType);
    }

    private static string ResolveOutputName(
        InferenceSession session,
        string configuredName,
        string[] preferredPatterns)
    {
        if (!string.IsNullOrWhiteSpace(configuredName) && session.OutputMetadata.ContainsKey(configuredName))
        {
            return configuredName;
        }

        var preferred = session.OutputMetadata.Keys
            .FirstOrDefault(name => preferredPatterns.Any(pattern =>
                name.Contains(pattern, StringComparison.OrdinalIgnoreCase)));

        return preferred ?? session.OutputMetadata.Keys.First();
    }
}
