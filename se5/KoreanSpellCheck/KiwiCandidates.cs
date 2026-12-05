using System.Text.RegularExpressions;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

internal enum IssueKind { Spelling, Spacing }
internal enum SuggestionReason { Typo, Particle, SingleMorpheme, DeterminerNoun, NounDeterminer, EndingNoun, Adverb, Auxiliary, DependentNoun, WordBoundary }

internal sealed record Candidate(string RuleId, IssueKind Kind, TextRange Range, string Replacement,
    SuggestionReason Reason = SuggestionReason.Typo, string? Context = null);

internal static partial class KiwiCandidates
{
    internal static bool IsHangul(char value) => value is >= '가' and <= '힣';

    // Scores are model scores, not probabilities. A small gap is a conservative
    // ambiguity signal, not proof that either grammatical analysis is correct.
    internal static bool HasPlausibleEndingAcrossBoundary(IReadOnlyList<AnalysisResult> analyses, int boundary,
        float maxScoreGap = 3.0f)
    {
        if (analyses.Count == 0) return false;
        var best = analyses[0].Score;
        return analyses.Skip(1).Any(analysis => best - analysis.Score <= maxScoreGap &&
            analysis.Tokens.Any(token => token.Start < boundary && token.End > boundary &&
                token.Tag is "EC" or "EF"));
    }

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
            if (original != token.Form && original.All(IsHangul) &&
                // Don't let an uncertain particle correction change its grammatical role.
                (token.Tag != "JKG" || original is not ("이" or "가" or "을" or "를" or "은" or "는")))
            {
                yield return new("kiwi.basic-typo", IssueKind.Spelling, new TextRange(token.Start, token.Length),
                    token.Form);
            }
        }
    }

    // Projection only: confidence filtering is independent of whitespace alignment.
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

    // Accept only model-proposed edits at dependable boundaries. This does not
    // generate spelling/grammar corrections or rewrite any token.
    internal static IEnumerable<Candidate> Filter(string text, IReadOnlyList<Morpheme> tokens,
        IEnumerable<Candidate> candidates)
    {
        var quoted = WrittenQuotation().Matches(text).Select(match => match.Groups["literal"])
            .Select(group => new TextRange(group.Index, group.Length)).ToArray();
        foreach (var candidate in candidates)
        {
            var range = candidate.Range;
            if (quoted.Any(item => range.Start < item.End && item.Start < range.End))
            {
                continue;
            }

            if (candidate.Kind == IssueKind.Spacing &&
                !IsReliableSpacing(text, tokens, candidate))
            {
                continue;
            }

            if (candidate.Kind == IssueKind.Spacing)
            {
                var left = tokens.LastOrDefault(token => token.End == range.Start && token.Length > 0);
                var right = tokens.FirstOrDefault(token => token.Start == range.End && token.Length > 0);
                var reason = SpacingReason(candidate, left, right);
                var context = left is not null && right is not null ? $"{left.Form} · {right.Form}" : null;
                yield return candidate with { Reason = reason, Context = context };
            }
            else
            {
                yield return candidate;
            }
        }
    }

    private static SuggestionReason SpacingReason(Candidate candidate, Morpheme? left, Morpheme? right)
    {
        if (candidate.Range.Length > 0)
            return right is not null && right.Tag.StartsWith('J') && left?.Tag is "NNG" or "NNP" or "NNB" or "NP" or "NR"
                ? SuggestionReason.Particle : SuggestionReason.SingleMorpheme;
        if (left?.Tag == "MM" && right?.Tag is "NNG" or "NNB") return SuggestionReason.DeterminerNoun;
        if (left?.Tag == "NNG" && right?.Tag == "MM") return SuggestionReason.NounDeterminer;
        if (left?.Tag == "ETM" && right?.Tag is "NNG" or "NNB") return SuggestionReason.EndingNoun;
        if (left?.Tag == "MAG") return SuggestionReason.Adverb;
        if (left is { Tag: "EC", Form: "고" } && right?.Tag == "VX") return SuggestionReason.Auxiliary;
        if (left is { Tag: "NNB", Form: "수" } && right?.Tag == "VA") return SuggestionReason.DependentNoun;
        return SuggestionReason.WordBoundary;
    }

    [GeneratedRegex("""
        (?: '(?<literal>[^'\r\n]+)' | "(?<literal>[^"\r\n]+)" | ‘(?<literal>[^’\r\n]+)’ | “(?<literal>[^”\r\n]+)” )
        \s*(?: 이?라고\s+(?:잘못\s+)?(?:쓰|썼|적|기재)
             | 이?라는\s+(?:표기|표현|단어|글자|문구|오타|말이\s+적혀) )
        """, RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant)]
    private static partial Regex WrittenQuotation();

    private static readonly HashSet<string> JoinedDemonstratives =
        ["그때", "이때", "저때", "그다음", "이날", "그날", "그해", "그달", "이곳", "그곳", "저곳", "그동안", "그사이"];

    private static readonly HashSet<string> IndependentAdverbs =
        ["너무", "아주", "정말", "다시", "지금", "내일", "오늘", "빨리", "그냥", "이미", "아직"];

    private static bool IsReliableSpacing(string text, IReadOnlyList<Morpheme> tokens, Candidate candidate)
    {
        var gap = candidate.Range;
        if (gap.Start <= 0 || gap.End >= text.Length ||
            !IsHangul(text[gap.Start - 1]) || !IsHangul(text[gap.End]))
        {
            return false;
        }

        var left = tokens.LastOrDefault(token => token.End == gap.Start && token.Length > 0);
        var right = tokens.FirstOrDefault(token => token.Start == gap.End && token.Length > 0);

        // Keep existing optional auxiliary spacing. Allow a merge only for a
        // particle/ending attached to its stem or a single analyzed morpheme.
        if (gap.Length > 0)
        {
            return candidate.Replacement.Length == 0 &&
                ((left is not null && right is not null &&
                    right.Tag.StartsWith('J') && left.Tag is "NNG" or "NNP" or "NNB" or "NP" or "NR") ||
                 tokens.Any(token => token.Start < gap.Start && token.End > gap.End && token.TypoCost == 0));
        }

        if (candidate.Replacement != " " ||
            tokens.Any(token => token.Start < gap.Start && gap.Start < token.End) ||
            left is null || right is null || left.Start < 0 || right.End > text.Length)
        {
            return false;
        }

        // Protect valid fused demonstratives, and don't mask a spelling error
        // with a misleading insertion (such as '몇 일' or '왠 일').
        if (left.Tag == "MM" && right.Tag is "NNG" or "NNB")
        {
            return !JoinedDemonstratives.Contains(text[left.Start..right.End]) &&
                left.Form != "왠" && !(left.Form == "몇" && right.Form == "일") &&
                (right.Tag == "NNG" || left.Form is "몇" or "두" or "세" or "네");
        }

        // A noun followed by a determiner and its noun is a word boundary. This
        // also covers a corrected noun immediately before the inserted space.
        if (left.Tag == "NNG" && right.Tag == "MM" &&
            tokens.Any(token => token.Start == right.End && token.Tag is "NNG" or "NNB"))
        {
            return true;
        }

        var predicate = right.Tag.StartsWith("VV", StringComparison.Ordinal) ||
            right.Tag.StartsWith("VA", StringComparison.Ordinal);
        var nominalPredicate = right.Tag == "NNG" &&
            tokens.Any(token => token.Start == right.End && token.Tag is "XSV" or "XSA");

        return ((left.Tag is "EC" or "EF" || left.Tag.StartsWith('J')) && (predicate || nominalPredicate)) ||
            (left.Tag == "ETM" && right.Tag is "NNG" or "NNB" && !nominalPredicate &&
             !tokens.Any(token => token.Start == right.End && token.Tag == "XSA")) ||
            (left.Tag == "MAG" && IndependentAdverbs.Contains(left.Form) && (predicate || right.Tag == "MAG")) ||
            (left.Tag == "MAG" && predicate &&
             ((left.Form == "안" && right.Form != "되") || (left.Form == "같이" && right.Form != "하")) &&
             (left.Start == 0 || !IsHangul(text[left.Start - 1]))) ||
            (left is { Tag: "EC", Form: "고" } && right.Tag == "VX" && right.Form is "싶" or "있") ||
            (left is { Tag: "NNB", Form: "수" } && right.Tag == "VA" && right.Form is "있" or "없" &&
             tokens.Any(token => token.Tag == "ETM" && token.End <= left.Start &&
                 text.AsSpan(token.End, left.Start - token.End).IndexOfAnyExcept(' ') < 0));
    }
}
