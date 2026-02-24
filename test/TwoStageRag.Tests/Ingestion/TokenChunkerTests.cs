using TwoStageRag.Ingestion.Configuration;
using TwoStageRag.Ingestion.Orchestration;
using TwoStageRag.Ingestion.Stages.Chunk;

namespace TwoStageRag.Tests.Ingestion;

public sealed class TokenChunkerTests
{
    private readonly TokenChunker _chunker = new();

    private static IngestDocument MakeDoc(string text, string docId = "d1", string section = "s1")
        => new(DocId: docId, Source: "src", Section: section, Text: text);

    [Fact]
    public void Chunk_EmptyText_ReturnsEmpty()
    {
        var result = _chunker.Chunk(MakeDoc(""), new ChunkingOptions { SizeTokens = 100 });
        Assert.Empty(result);
    }

    [Fact]
    public void Chunk_WhitespaceOnly_ReturnsEmpty()
    {
        var result = _chunker.Chunk(MakeDoc("   "), new ChunkingOptions { SizeTokens = 100 });
        Assert.Empty(result);
    }

    [Fact]
    public void Chunk_ShortText_ReturnsSingleChunk()
    {
        var result = _chunker.Chunk(MakeDoc("hello world"), new ChunkingOptions { SizeTokens = 100, OverlapTokens = 0 });
        Assert.Single(result);
        Assert.Contains("hello", result[0].Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("world", result[0].Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Chunk_ExactSizeText_ReturnsSingleChunk()
    {
        var words = string.Join(" ", Enumerable.Range(0, 16).Select(i => $"w{i}"));
        var result = _chunker.Chunk(MakeDoc(words), new ChunkingOptions { SizeTokens = 16, OverlapTokens = 0 });
        Assert.Single(result);
        Assert.Equal(16, result[0].TokenCount);
    }

    [Fact]
    public void Chunk_LargeText_ProducesMultipleChunks()
    {
        var words = string.Join(" ", Enumerable.Range(0, 100).Select(i => $"word{i}"));
        var result = _chunker.Chunk(MakeDoc(words), new ChunkingOptions { SizeTokens = 30, OverlapTokens = 5 });
        Assert.True(result.Count > 1);

        foreach (var chunk in result)
        {
            Assert.True(chunk.TokenCount <= 30);
            Assert.StartsWith("d1:", chunk.ChunkId);
        }
    }

    [Fact]
    public void Chunk_WithOverlap_ChunksShareTokens()
    {
        var words = string.Join(" ", Enumerable.Range(0, 40).Select(i => $"w{i}"));
        var result = _chunker.Chunk(MakeDoc(words), new ChunkingOptions { SizeTokens = 20, OverlapTokens = 5 });

        Assert.True(result.Count >= 2);
        var firstWords = result[0].Text.Split(' ');
        var secondWords = result[1].Text.Split(' ');
        var overlap = firstWords.Intersect(secondWords).Count();
        Assert.True(overlap > 0, "Chunks should share overlapping tokens");
    }

    [Fact]
    public void Chunk_SetsMetadataCorrectly()
    {
        var doc = new IngestDocument("doc-x", "source.md", "Section A", "hello world test", Tags: new[] { "tag1" });
        var result = _chunker.Chunk(doc, new ChunkingOptions { SizeTokens = 100 });

        Assert.Single(result);
        Assert.Equal("doc-x", result[0].DocId);
        Assert.Equal("source.md", result[0].Source);
        Assert.StartsWith("Section A", result[0].Section);
        Assert.Contains("tag1", result[0].Tags);
        Assert.True(result[0].TokenCount > 0);
        Assert.Empty(result[0].Vector);
    }
}
