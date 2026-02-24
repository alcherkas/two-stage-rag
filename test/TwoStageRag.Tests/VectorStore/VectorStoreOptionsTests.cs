using TwoStageRag.Shared;
using Xunit;

namespace TwoStageRag.Tests.VectorStore;

public class VectorStoreOptionsTests
{
    [Fact]
    public void Default_Provider_IsInMemory()
    {
        var options = new VectorStoreOptions();
        Assert.Equal(VectorStoreProvider.InMemory, options.Provider);
    }

    [Theory]
    [InlineData(VectorStoreProvider.InMemory)]
    [InlineData(VectorStoreProvider.Postgres)]
    public void Provider_CanBeSet(VectorStoreProvider provider)
    {
        var options = new VectorStoreOptions { Provider = provider };
        Assert.Equal(provider, options.Provider);
    }

    [Fact]
    public void Provider_Enum_HasExpectedValues()
    {
        var values = Enum.GetValues<VectorStoreProvider>();
        Assert.Equal(2, values.Length);
        Assert.Contains(VectorStoreProvider.InMemory, values);
        Assert.Contains(VectorStoreProvider.Postgres, values);
    }
}
