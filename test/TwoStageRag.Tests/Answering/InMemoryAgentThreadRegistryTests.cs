using Microsoft.Agents.AI;
using TwoStageRag.Answering.Threading;

namespace TwoStageRag.Tests.Answering;

public sealed class InMemoryAgentThreadRegistryTests
{
    [Fact]
    public void GetOrCreate_NullConversationId_ReturnsNull()
    {
        var registry = new InMemoryAgentThreadRegistry();
        var agent = CreateFakeAgent();

        Assert.Null(registry.GetOrCreate(agent, null));
        Assert.Null(registry.GetOrCreate(agent, ""));
        Assert.Null(registry.GetOrCreate(agent, "  "));
    }

    [Fact]
    public void GetOrCreate_SameId_ReturnsSameThread()
    {
        var registry = new InMemoryAgentThreadRegistry();
        var agent = CreateFakeAgent();

        var thread1 = registry.GetOrCreate(agent, "conv-1");
        var thread2 = registry.GetOrCreate(agent, "conv-1");

        Assert.NotNull(thread1);
        Assert.Same(thread1, thread2);
    }

    [Fact]
    public void GetOrCreate_DifferentIds_ReturnsDifferentThreads()
    {
        var registry = new InMemoryAgentThreadRegistry();
        var agent = CreateFakeAgent();

        var thread1 = registry.GetOrCreate(agent, "conv-1");
        var thread2 = registry.GetOrCreate(agent, "conv-2");

        Assert.NotNull(thread1);
        Assert.NotNull(thread2);
        Assert.NotSame(thread1, thread2);
    }

    private static AIAgent CreateFakeAgent()
    {
        return new ChatClientAgent(
            chatClient: new TwoStageRag.Tests.Fakes.FakeChatClient(),
            name: "test-agent");
    }
}
