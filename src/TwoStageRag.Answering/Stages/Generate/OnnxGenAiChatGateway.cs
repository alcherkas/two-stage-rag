using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntimeGenAI;
using TwoStageRag.Shared.Onnx;

namespace TwoStageRag.Answering.Stages.Generate;

public sealed class OnnxGenAiChatGateway : IChatClient
{
    private readonly OnnxGenerationOptions _options;
    private readonly Lazy<IChatClient> _inner;

    public OnnxGenAiChatGateway(IOptions<OnnxModelOptions> options)
    {
        _options = options.Value.Generation;
        _inner = new Lazy<IChatClient>(CreateInner, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        return _inner.Value.GetResponseAsync(messages, options, cancellationToken);
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        return _inner.Value.GetStreamingResponseAsync(messages, options, cancellationToken);
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        if (serviceType == typeof(OnnxGenAiChatGateway)) return this;
        // Defer model loading — only forward when the inner client is already created
        return _inner.IsValueCreated ? _inner.Value.GetService(serviceType, serviceKey) : null;
    }

    public void Dispose()
    {
        if (_inner.IsValueCreated)
        {
            _inner.Value.Dispose();
        }
    }

    private IChatClient CreateInner()
    {
        if (string.IsNullOrWhiteSpace(_options.ModelPath))
        {
            throw new InvalidOperationException("Onnx:Generation:ModelPath is required.");
        }

        var modelPath = Path.GetFullPath(_options.ModelPath);

        if (!Directory.Exists(modelPath))
        {
            throw new DirectoryNotFoundException(
                $"ONNX GenAI model directory was not found: {modelPath}");
        }

        var chatClientOptions = new OnnxRuntimeGenAIChatClientOptions
        {
            EnableCaching = _options.EnableCaching
        };

        if (_options.StopSequences.Count > 0)
        {
            chatClientOptions.StopSequences = _options.StopSequences;
        }

        if (_options.UseRawPromptFormatter)
        {
            chatClientOptions.PromptFormatter = static (messages, _) =>
                string.Join(
                    Environment.NewLine,
                    messages
                        .Select(message => message.Text)
                        .Where(text => !string.IsNullOrWhiteSpace(text)));
        }

        return new OnnxRuntimeGenAIChatClient(modelPath, chatClientOptions);
    }
}
