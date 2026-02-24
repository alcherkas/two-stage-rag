using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;
using Pgvector;
using TwoStageRag.Shared;
using TwoStageRag.Shared.Models;

namespace TwoStageRag.VectorStore.Postgres;

public sealed class PostgresVectorStore : IVectorStore, IAsyncDisposable
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<PostgresVectorStore> _logger;
    private readonly int _embeddingDimension;
    private bool _migrated;

    public PostgresVectorStore(
        NpgsqlDataSource dataSource,
        IOptions<PostgresVectorStoreOptions> options,
        ILogger<PostgresVectorStore> logger)
    {
        _dataSource = dataSource;
        _logger = logger;
        _embeddingDimension = options.Value.EmbeddingDimension;

        if (options.Value.AutoMigrate)
        {
            EnsureSchemaAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
    }

    public async Task UpsertAsync(IReadOnlyList<ChunkRecord> chunks, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        if (chunks.Count == 0) return;

        await EnsureSchemaAsync(cancellationToken);

        await using var conn = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var batch = new NpgsqlBatch(conn);

        foreach (var chunk in chunks)
        {
            var cmd = new NpgsqlBatchCommand(
                """
                INSERT INTO chunks (chunk_id, doc_id, source, section, text, token_count, tags, updated_at, vector)
                VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9)
                ON CONFLICT (chunk_id) DO UPDATE SET
                    doc_id = EXCLUDED.doc_id,
                    source = EXCLUDED.source,
                    section = EXCLUDED.section,
                    text = EXCLUDED.text,
                    token_count = EXCLUDED.token_count,
                    tags = EXCLUDED.tags,
                    updated_at = EXCLUDED.updated_at,
                    vector = EXCLUDED.vector
                """);

            cmd.Parameters.AddWithValue(NpgsqlDbType.Text, chunk.ChunkId);
            cmd.Parameters.AddWithValue(NpgsqlDbType.Text, chunk.DocId);
            cmd.Parameters.AddWithValue(NpgsqlDbType.Text, chunk.Source);
            cmd.Parameters.AddWithValue(NpgsqlDbType.Text, chunk.Section);
            cmd.Parameters.AddWithValue(NpgsqlDbType.Text, chunk.Text);
            cmd.Parameters.AddWithValue(NpgsqlDbType.Integer, chunk.TokenCount);
            cmd.Parameters.AddWithValue(NpgsqlDbType.Array | NpgsqlDbType.Text, chunk.Tags.ToArray());
            cmd.Parameters.AddWithValue(NpgsqlDbType.TimestampTz, chunk.UpdatedAt);
            cmd.Parameters.AddWithValue(new Vector(chunk.Vector));

            batch.BatchCommands.Add(cmd);
        }

        await batch.ExecuteNonQueryAsync(cancellationToken);
        _logger.LogDebug("Upserted {Count} chunks", chunks.Count);
    }

    public async Task<IReadOnlyList<RetrievedChunk>> SearchAsync(
        float[] queryVector,
        int topK,
        FilterSpec? filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(queryVector);
        await EnsureSchemaAsync(cancellationToken);

        var sql = new StringBuilder();
        sql.Append(
            """
            SELECT chunk_id, doc_id, source, section, text, token_count, tags, updated_at, vector,
                   1 - (vector <=> $1::vector) AS score
            FROM chunks
            """);

        var paramIndex = 2;
        var filters = new List<string>();

        if (filter?.Sources is { Count: > 0 })
        {
            filters.Add($"source = ANY(${paramIndex})");
            paramIndex++;
        }

        if (filter?.Tags is { Count: > 0 })
        {
            filters.Add($"tags && ${paramIndex}");
            paramIndex++;
        }

        if (filters.Count > 0)
        {
            sql.Append(" WHERE ");
            sql.Append(string.Join(" AND ", filters));
        }

        sql.Append($" ORDER BY vector <=> $1::vector LIMIT ${paramIndex}");

        await using var conn = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var cmd = new NpgsqlCommand(sql.ToString(), conn);

        cmd.Parameters.AddWithValue(new Vector(queryVector));

        if (filter?.Sources is { Count: > 0 })
        {
            cmd.Parameters.AddWithValue(NpgsqlDbType.Array | NpgsqlDbType.Text, filter.Sources.ToArray());
        }

        if (filter?.Tags is { Count: > 0 })
        {
            cmd.Parameters.AddWithValue(NpgsqlDbType.Array | NpgsqlDbType.Text, filter.Tags.ToArray());
        }

        cmd.Parameters.AddWithValue(NpgsqlDbType.Integer, Math.Max(1, topK));

        var results = new List<RetrievedChunk>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            var chunk = new ChunkRecord(
                ChunkId: reader.GetString(0),
                DocId: reader.GetString(1),
                Source: reader.GetString(2),
                Section: reader.GetString(3),
                Text: reader.GetString(4),
                TokenCount: reader.GetInt32(5),
                Tags: reader.GetFieldValue<string[]>(6),
                UpdatedAt: reader.GetFieldValue<DateTimeOffset>(7),
                Vector: reader.GetFieldValue<Vector>(8).ToArray());

            var score = reader.GetFloat(9);
            results.Add(new RetrievedChunk(chunk, score));
        }

        return results;
    }

    public async Task<int> CountAsync(CancellationToken cancellationToken)
    {
        await EnsureSchemaAsync(cancellationToken);

        await using var conn = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var cmd = new NpgsqlCommand("SELECT COUNT(*)::int FROM chunks", conn);

        var result = await cmd.ExecuteScalarAsync(cancellationToken);
        return (int)(result ?? 0);
    }

    public async ValueTask DisposeAsync()
    {
        await _dataSource.DisposeAsync();
    }

    private async Task EnsureSchemaAsync(CancellationToken cancellationToken)
    {
        if (_migrated) return;

        await using var conn = await _dataSource.OpenConnectionAsync(cancellationToken);

        var ddl = string.Format(
            """
            CREATE EXTENSION IF NOT EXISTS vector;

            CREATE TABLE IF NOT EXISTS chunks (
                chunk_id    TEXT PRIMARY KEY,
                doc_id      TEXT NOT NULL,
                source      TEXT NOT NULL,
                section     TEXT NOT NULL,
                text        TEXT NOT NULL,
                token_count INTEGER NOT NULL,
                tags        TEXT[] NOT NULL DEFAULT '{}'::text[],
                updated_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                vector      vector({0}) NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_chunks_source ON chunks (source);
            CREATE INDEX IF NOT EXISTS ix_chunks_tags ON chunks USING gin (tags);
            """, _embeddingDimension);

        await using var cmd = new NpgsqlCommand(ddl, conn);

        await cmd.ExecuteNonQueryAsync(cancellationToken);

        _migrated = true;
        _logger.LogInformation("PostgreSQL vector store schema ensured (dimension={Dimension})", _embeddingDimension);
    }
}
