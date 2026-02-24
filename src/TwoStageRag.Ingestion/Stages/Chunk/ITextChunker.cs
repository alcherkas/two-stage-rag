using TwoStageRag.Ingestion.Configuration;
using TwoStageRag.Ingestion.Orchestration;
using TwoStageRag.Shared.Models;

namespace TwoStageRag.Ingestion.Stages.Chunk;

public interface ITextChunker
{
    IReadOnlyList<ChunkRecord> Chunk(IngestDocument document, ChunkingOptions options);
}
