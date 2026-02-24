using Microsoft.Extensions.AI;

namespace TwoStageRag.Tests.Fakes;

public sealed class FakeEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    private readonly int _dimensions;

    public FakeEmbeddingGenerator(int dimensions = 3)
    {
        _dimensions = dimensions;
    }

    public List<string> EmbeddedValues { get; } = new();

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values,
        EmbeddingGenerationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var output = new GeneratedEmbeddings<Embedding<float>>();

        foreach (var value in values)
        {
            EmbeddedValues.Add(value);
            var vector = new float[_dimensions];
            var hash = value.GetHashCode();
            for (var i = 0; i < _dimensions; i++)
            {
                vector[i] = ((hash >> (i * 8)) & 0xFF) / 255f;
            }

            output.Add(new Embedding<float>(vector));
        }

        return Task.FromResult(output);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
