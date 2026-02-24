using System.Text;
using TwoStageRag.Answering.Stages.Rerank;
using TwoStageRag.Shared.Text;

namespace TwoStageRag.Answering.Stages.Context;

public sealed class ContextBuilder : IContextBuilder
{
    public Task<ContextBundle> BuildAsync(
        IReadOnlyList<RerankedChunk> chunks,
        int maxTokens,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chunks);

        if (chunks.Count == 0)
        {
            return Task.FromResult(new ContextBundle(string.Empty, Array.Empty<RerankedChunk>(), 0));
        }

        var budget = Math.Max(128, maxTokens);
        var selected = new List<RerankedChunk>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var builder = new StringBuilder();
        var usedTokens = 0;

        foreach (var item in chunks.OrderByDescending(static chunk => chunk.RerankScore))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!seen.Add(item.Retrieved.Chunk.Text))
            {
                continue;
            }

            var block = BuildContextBlock(item, selected.Count + 1);
            var blockTokens = Tokenization.EstimateTokens(block);
            if (usedTokens + blockTokens > budget)
            {
                break;
            }

            usedTokens += blockTokens;
            selected.Add(item);
            builder.AppendLine(block);
        }

        return Task.FromResult(new ContextBundle(
            ContextText: builder.ToString().Trim(),
            IncludedChunks: selected,
            ApproxTokenCount: usedTokens));
    }

    private static string BuildContextBlock(RerankedChunk chunk, int index)
    {
        var meta = chunk.Retrieved.Chunk;

        return $"""
            [{index}] doc_id={meta.DocId} source={meta.Source} section={meta.Section} retrieve_score={chunk.Retrieved.Score:F3} rerank_score={chunk.RerankScore:F3}
            {meta.Text}
            """;
    }
}
