using Microsoft.Agents.AI;

namespace TwoStageRag.Answering.Threading;

public interface IAgentThreadRegistry
{
    AgentThread? GetOrCreate(AIAgent agent, string? conversationId);
}
