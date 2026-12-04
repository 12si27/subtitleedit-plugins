namespace SubtitleEdit.Plugins.KoreanSpellCheck;

internal enum IssueKind { Spelling, Spacing }

internal sealed record Candidate(string RuleId, IssueKind Kind, TextRange Range, string Replacement);

internal static class KiwiCandidates
{
    internal static bool IsHangul(char value) => value is >= '가' and <= '힣';

    internal static IEnumerable<Candidate> Typos(string text, IReadOnlyList<Morpheme> tokens)
    {
        foreach (var token in tokens)
        {
            // A decomposed ending or overlapping token is not a standalone surface edit.
            if (!(token.TypoCost > 0) || token.Length <= 0 || token.Start < 0 || token.End > text.Length ||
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
                    token.Form);
            }
        }
    }

    internal static IEnumerable<Candidate> Spacing(string text, string spaced)
    {
        // Align the original characters before turning whitespace changes into source edits.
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
            if (gapLength != spacedGapLength && gapStart > 0 && before < text.Length && after < spaced.Length &&
                text.AsSpan(gapStart, gapLength).IndexOfAnyExcept(' ') < 0 &&
                spaced.AsSpan(spacedGapStart, spacedGapLength).IndexOfAnyExcept(' ') < 0)
            {
                yield return new("kiwi.spacing", IssueKind.Spacing, new TextRange(gapStart, gapLength),
                    spaced.Substring(spacedGapStart, spacedGapLength));
            }

            before++;
            after++;
        }
    }
}
