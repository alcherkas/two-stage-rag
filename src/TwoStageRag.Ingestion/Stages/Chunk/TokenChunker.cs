using System.Security.Cryptography;
using System.Text;
using TwoStageRag.Ingestion.Configuration;
using TwoStageRag.Ingestion.Orchestration;
using TwoStageRag.Shared.Models;
using TwoStageRag.Shared.Text;

namespace TwoStageRag.Ingestion.Stages.Chunk;

public sealed class TokenChunker : ITextChunker
{
    public IReadOnlyList<ChunkRecord> Chunk(IngestDocument document, ChunkingOptions options)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);

        var tokens = Tokenization.SplitWords(document.Text);
        if (tokens.Count == 0)
        {
            return Array.Empty<ChunkRecord>();
        }

        var tokenArray = tokens as string[] ?? tokens.ToArray();
        var size = Math.Max(16, options.SizeTokens);
        var overlap = Math.Clamp(options.OverlapTokens, 0, size - 1);
        var step = Math.Max(1, size - overlap);
        var chunks = new List<ChunkRecord>();
        var sectionKey = BuildSectionKey(document.Section);

        var chunkIndex = 0;
        for (var start = 0; start < tokenArray.Length; start += step)
        {
            var length = Math.Min(size, tokenArray.Length - start);
            var chunkText = string.Join(" ", tokenArray, start, length);
            var section = $"{document.Section} (chunk {chunkIndex + 1})";

            chunks.Add(new ChunkRecord(
                ChunkId: $"{document.DocId}:{sectionKey}:{chunkIndex}",
                DocId: document.DocId,
                Source: document.Source,
                Section: section,
                Text: chunkText,
                TokenCount: length,
                Tags: document.Tags?.ToArray() ?? Array.Empty<string>(),
                UpdatedAt: document.UpdatedAt ?? DateTimeOffset.UtcNow,
                Vector: Array.Empty<float>()));

            chunkIndex++;
            if (start + length >= tokenArray.Length)
            {
                break;
            }
        }

        return chunks;
    }

    private static string BuildSectionKey(string section)
    {
        var bytes = Encoding.UTF8.GetBytes(section ?? string.Empty);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash[..4]).ToLowerInvariant();
    }
}
