namespace TwoStageRag.Shared;

public sealed class VectorStoreOptions
{
    public VectorStoreProvider Provider { get; set; } = VectorStoreProvider.InMemory;
}

public enum VectorStoreProvider
{
    InMemory,
    Postgres
}
