using TwoStageRag.VectorStore.Postgres;
using Xunit;

namespace TwoStageRag.Tests.VectorStore;

public class PostgresVectorStoreOptionsTests
{
    [Fact]
    public void Defaults_AreCorrect()
    {
        var options = new PostgresVectorStoreOptions();

        Assert.Equal(string.Empty, options.ConnectionString);
        Assert.Equal(384, options.EmbeddingDimension);
        Assert.True(options.AutoMigrate);
    }

    [Theory]
    [InlineData(128)]
    [InlineData(384)]
    [InlineData(768)]
    [InlineData(1536)]
    public void EmbeddingDimension_CanBeSet(int dimension)
    {
        var options = new PostgresVectorStoreOptions { EmbeddingDimension = dimension };
        Assert.Equal(dimension, options.EmbeddingDimension);
    }

    [Fact]
    public void ConnectionString_CanBeSet()
    {
        var options = new PostgresVectorStoreOptions
        {
            ConnectionString = "Host=localhost;Database=rag;Username=app;Password=secret"
        };

        Assert.Equal("Host=localhost;Database=rag;Username=app;Password=secret", options.ConnectionString);
    }

    [Fact]
    public void AutoMigrate_CanBeDisabled()
    {
        var options = new PostgresVectorStoreOptions { AutoMigrate = false };
        Assert.False(options.AutoMigrate);
    }
}
