using TwoStageRag.Shared.Models;

namespace TwoStageRag.Answering.Contracts;

public sealed record RagRequest(
    string Query,
    string? ConversationId = null,
    FilterSpec? Filter = null,
    int? TopKRetrieve = null,
    int? TopKRerank = null);
