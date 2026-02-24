using Microsoft.ML.Tokenizers;

namespace TwoStageRag.Shared.Onnx;

internal static class BertOnnxInputBuilder
{
    public static BertTokenizer CreateTokenizer(string vocabPath, bool lowerCase)
    {
        if (!File.Exists(vocabPath))
        {
            throw new FileNotFoundException(
                $"Tokenizer vocab file was not found: {vocabPath}",
                vocabPath);
        }

        var options = new BertOptions
        {
            LowerCaseBeforeTokenization = lowerCase,
            ApplyBasicTokenization = true,
            SplitOnSpecialTokens = true,
            IndividuallyTokenizeCjk = true,
            RemoveNonSpacingMarks = false
        };

        return BertTokenizer.Create(vocabPath, options);
    }

    public static (long[] InputIds, long[] AttentionMask, long[] TokenTypeIds) EncodeSingle(
        BertTokenizer tokenizer,
        string text,
        int maxTokens)
    {
        var encoded = tokenizer.EncodeToIds(
            text,
            addSpecialTokens: true,
            considerPreTokenization: true,
            considerNormalization: true);

        return BuildPadded(
            tokenizer: tokenizer,
            inputIds: encoded,
            tokenTypeIds: Enumerable.Repeat(0, encoded.Count),
            maxTokens: maxTokens);
    }

    public static (long[] InputIds, long[] AttentionMask, long[] TokenTypeIds) EncodePair(
        BertTokenizer tokenizer,
        string textA,
        string textB,
        int maxTokens)
    {
        var first = tokenizer.EncodeToIds(
            textA,
            addSpecialTokens: false,
            considerPreTokenization: true,
            considerNormalization: true);

        var second = tokenizer.EncodeToIds(
            textB,
            addSpecialTokens: false,
            considerPreTokenization: true,
            considerNormalization: true);

        var inputs = tokenizer.BuildInputsWithSpecialTokens(first, second);
        var tokenTypes = tokenizer.CreateTokenTypeIdsFromSequences(first, second);

        return BuildPadded(tokenizer, inputs, tokenTypes, maxTokens);
    }

    private static (long[] InputIds, long[] AttentionMask, long[] TokenTypeIds) BuildPadded(
        BertTokenizer tokenizer,
        IEnumerable<int> inputIds,
        IEnumerable<int> tokenTypeIds,
        int maxTokens)
    {
        var limit = Math.Max(8, maxTokens);
        var ids = inputIds.Take(limit).ToArray();
        var types = tokenTypeIds.Take(limit).ToArray();

        var count = ids.Length;
        var paddedIds = new long[count];
        var attention = new long[count];
        var paddedTypes = new long[count];

        for (var i = 0; i < count; i++)
        {
            paddedIds[i] = ids[i];
            attention[i] = 1;
            paddedTypes[i] = i < types.Length ? types[i] : 0;
        }

        return (paddedIds, attention, paddedTypes);
    }
}
