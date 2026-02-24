using TwoStageRag.Answering.Stages.Context;
using TwoStageRag.Answering.Stages.Generate;
using TwoStageRag.Answering.Stages.Rerank;

namespace TwoStageRag.Tests.Answering;

public sealed class RagPromptComposerTests
{
    [Fact]
    public void Compose_IncludesAllSections()
    {
        var context = new ContextBundle("chunk text here", Array.Empty<RerankedChunk>(), 10);
        var result = RagPromptComposer.Compose("Be helpful.", "What is RAG?", context);

        Assert.Contains("Be helpful.", result);
        Assert.Contains("What is RAG?", result);
        Assert.Contains("chunk text here", result);
        Assert.Contains("CONTEXT_START", result);
        Assert.Contains("CONTEXT_END", result);
        Assert.Contains("SYSTEM_INSTRUCTIONS", result);
        Assert.Contains("QUESTION", result);
    }
}
