using TwoStageRag.Shared.Text;

namespace TwoStageRag.Tests.Shared;

public sealed class TokenizationTests
{
    [Fact]
    public void SplitWords_EmptyInput_ReturnsEmpty()
    {
        Assert.Empty(Tokenization.SplitWords(""));
        Assert.Empty(Tokenization.SplitWords("   "));
        Assert.Empty(Tokenization.SplitWords(null!));
    }

    [Fact]
    public void SplitWords_SimpleText_SplitsOnWhitespace()
    {
        var result = Tokenization.SplitWords("hello world test");
        Assert.Equal(3, result.Count);
        Assert.Equal("hello", result[0]);
        Assert.Equal("world", result[1]);
        Assert.Equal("test", result[2]);
    }

    [Fact]
    public void SplitWords_PreservesDashesAndDots()
    {
        var result = Tokenization.SplitWords("C# is great. Don't forget 192.168.1.1");
        var joined = string.Join(" ", result);
        Assert.Contains("c#", joined);
        Assert.Contains("don't", joined);
        Assert.Contains("192.168.1.1", joined);
    }

    [Fact]
    public void Normalize_LowerCases()
    {
        Assert.Equal("hello world", Tokenization.Normalize("HELLO WORLD"));
    }

    [Fact]
    public void Normalize_EmptyInput_ReturnsEmpty()
    {
        Assert.Equal(string.Empty, Tokenization.Normalize(""));
        Assert.Equal(string.Empty, Tokenization.Normalize("   "));
    }

    [Fact]
    public void EstimateTokens_ReturnsWordCount()
    {
        Assert.Equal(0, Tokenization.EstimateTokens(""));
        Assert.Equal(3, Tokenization.EstimateTokens("one two three"));
    }
}
