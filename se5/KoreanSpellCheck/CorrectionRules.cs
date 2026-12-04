using System.Text.RegularExpressions;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

internal enum IssueKind { Spelling, Spacing, Grammar }

internal sealed record Candidate(string RuleId, IssueKind Kind, TextRange Range, string Replacement, string Reason);

internal static partial class CorrectionRules
{
    internal static bool IsHangul(char value) => value is >= '가' and <= '힣';

    internal static IEnumerable<Candidate> Spelling(string text)
    {
        foreach (Match match in IncorrectPastTense().Matches(text))
        {
            yield return new("ko.dwaet-past", IssueKind.Spelling, new TextRange(match.Index, match.Length),
                "됐" + match.Value[1..], "'되었-'을 줄일 때는 '됐-'으로 씁니다.");
        }
    }

    [GeneratedRegex(@"(?<![\p{L}\p{M}\p{N}_])됬(?:습니다|다고|어|다)(?![\p{L}\p{M}\p{N}_])")]
    private static partial Regex IncorrectPastTense();

    internal static IEnumerable<Candidate> KiwiTypos(string text, IReadOnlyList<Morpheme> tokens)
    {
        foreach (var token in tokens)
        {
            // A decomposed ending or overlapping token is not a standalone surface edit.
            if (!(token.TypoCost > 0) || token.Length <= 0 || token.Start < 0 || token.End > text.Length ||
                token.Tag is "NNP" or "NP" or "IC" || token.Tag.StartsWith('J') ||
                token.Form.Length == 0 || !token.Form.All(IsHangul) ||
                tokens.Any(other => !ReferenceEquals(other, token) && other.Length > 0 &&
                    token.Start < other.End && other.Start < token.End))
            {
                continue;
            }

            var original = text.Substring(token.Start, token.Length);
            if (original != token.Form && original.All(IsHangul))
            {
                yield return new("kiwi.basic-typo", IssueKind.Spelling, new TextRange(token.Start, token.Length),
                    token.Form, "Kiwi 기본 오타 사전에서 이 문맥에 맞는 표기를 찾았습니다.");
            }
        }
    }

    internal static IEnumerable<Candidate> Grammar(string text, IReadOnlyList<Morpheme> tokens)
    {
        for (var index = 1; index < tokens.Count; index++)
        {
            var left = tokens[index - 1];
            var right = tokens[index];
            if (left.Sentence != right.Sentence || left.End != right.Start ||
                left.Length <= 0 || right.Length != 1 || left.Start < 0 || right.End > text.Length)
            {
                continue;
            }

            if (left is { Form: "되", Tag: "VV", Length: 1 } && right is { Form: "요", Tag: "EF" } &&
                text[left.Start] == '되' && text[right.Start] == '요')
            {
                yield return new("ko.dwaeyo", IssueKind.Grammar, new TextRange(left.Start, 2),
                    "돼요", "어간 '되-'에 '-어요'가 붙은 '되어요'는 '돼요'로 줄여 씁니다.");
            }

            if (left.Tag is not ("NNG" or "NNP" or "NNB" or "NP") ||
                right.Tag != "JKO" || right.Form is not ("을" or "를") || !IsHangul(text[right.Start - 1]))
            {
                continue;
            }

            var particle = text[right.Start];
            var hasFinalConsonant = (text[right.Start - 1] - '가') % 28 != 0;
            var expected = hasFinalConsonant ? '을' : '를';
            if (particle is '을' or '를' && particle != expected)
            {
                yield return new("ko.object-particle", IssueKind.Grammar, new TextRange(right.Start, 1),
                    expected.ToString(), hasFinalConsonant
                        ? "받침이 있는 말 뒤에는 목적격 조사 '을'을 씁니다."
                        : "받침이 없는 말 뒤에는 목적격 조사 '를'을 씁니다.");
            }
        }
    }

    internal static IEnumerable<Candidate> Spacing(string text, string spaced, IReadOnlyList<Morpheme> tokens)
    {
        // Match the n-th non-space character to itself. Reject normalization
        // that changes anything other than whitespace before using its offsets.
        if (!text.Where(c => !char.IsWhiteSpace(c)).SequenceEqual(spaced.Where(c => !char.IsWhiteSpace(c))))
        {
            yield break;
        }

        var before = 0;
        var after = 0;
        while (before < text.Length && after < spaced.Length)
        {
            var gapStart = before;
            var spacedGapStart = after;
            while (before < text.Length && char.IsWhiteSpace(text[before])) before++;
            while (after < spaced.Length && char.IsWhiteSpace(spaced[after])) after++;
            var gapLength = before - gapStart;
            var spacedGapLength = after - spacedGapStart;
            if (gapLength == 0 && spacedGapLength == 1 && spaced[spacedGapStart] == ' ' &&
                gapStart > 0 && before < text.Length && IsHangul(text[before - 1]) && IsHangul(text[before]) &&
                IsClearWordBoundary(tokens, before))
            {
                yield return new("kiwi.spacing", IssueKind.Spacing, new TextRange(before, 0),
                    " ", "형태소 분석에서 이 위치를 서로 다른 단어의 경계로 판단했습니다.");
            }

            before++;
            after++;
        }
    }

    private static bool IsClearWordBoundary(IReadOnlyList<Morpheme> tokens, int offset)
    {
        if (tokens.Any(token => token.Start < offset && offset < token.End))
        {
            return false;
        }

        var left = tokens.LastOrDefault(token => token.End == offset && token.Length > 0);
        var right = tokens.FirstOrDefault(token => token.Start == offset && token.Length > 0);
        return left is not null && right is not null && left.Sentence == right.Sentence &&
            ((left.Tag == "MM" && right.Tag == "NNG") ||
             ((left.Tag is "EC" or "EF" || left.Tag.StartsWith('J')) &&
                (right.Tag.StartsWith("VV", StringComparison.Ordinal) || right.Tag.StartsWith("VA", StringComparison.Ordinal))));
    }
}
