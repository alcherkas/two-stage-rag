using TwoStageRag.Answering.Stages.Context;

namespace TwoStageRag.Answering.Stages.Generate;

internal static class RagPromptComposer
{
    public static string Compose(
        string systemInstructions,
        string question,
        ContextBundle context)
    {
        return $"""
            SYSTEM_INSTRUCTIONS:
            {systemInstructions}

            QUESTION:
            {question}

            CONTEXT_START
            {context.ContextText}
            CONTEXT_END

            Return a concise answer grounded in CONTEXT. Include citations in the format [doc_id:section].
            """;
    }
}
