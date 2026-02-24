using System.Collections.Concurrent;
using Microsoft.Agents.AI;

namespace TwoStageRag.Answering.Threading;

public sealed class InMemoryAgentThreadRegistry : IAgentThreadRegistry
{
    private const int MaxEntries = 1000;

    private readonly ConcurrentDictionary<string, (AgentThread Thread, long Ticks)> _threads =
        new(StringComparer.OrdinalIgnoreCase);

    public AgentThread? GetOrCreate(AIAgent agent, string? conversationId)
    {
        ArgumentNullException.ThrowIfNull(agent);

        if (string.IsNullOrWhiteSpace(conversationId))
        {
            return null;
        }

        var entry = _threads.AddOrUpdate(
            conversationId,
            _ => (agent.GetNewThread(), Environment.TickCount64),
            (_, existing) => (existing.Thread, Environment.TickCount64));

        if (_threads.Count > MaxEntries)
        {
            EvictOldest();
        }

        return entry.Thread;
    }

    private void EvictOldest()
    {
        var toRemove = _threads
            .OrderBy(static kvp => kvp.Value.Ticks)
            .Take(_threads.Count - MaxEntries)
            .Select(static kvp => kvp.Key)
            .ToArray();

        foreach (var key in toRemove)
        {
            _threads.TryRemove(key, out _);
        }
    }
}
