namespace TwoStageRag.VectorStore.Postgres;

public sealed class PostgresVectorStoreOptions
{
    public string ConnectionString { get; set; } = string.Empty;
    public int EmbeddingDimension { get; set; } = 384;
    public bool AutoMigrate { get; set; } = true;
}
