using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

internal sealed record DiffPart(string Text, bool Changed = false);

internal sealed partial record CueDiff(IReadOnlyList<DiffPart> Before, IReadOnlyList<DiffPart> After)
{
    internal static CueDiff Create(string original, IReadOnlyList<Suggestion> suggestions)
    {
        var revised = new StringBuilder(original.Length);
        var beforeHighlights = new List<TextRange>(suggestions.Count);
        var afterHighlights = new List<TextRange>(suggestions.Count);
        var cursor = 0;
        foreach (var suggestion in suggestions)
        {
            var range = suggestion.Source.Range;
            var replacement = suggestion.Candidate.Replacement;
            revised.Append(original, cursor, range.Start - cursor);
            var revisedStart = revised.Length;
            revised.Append(replacement);
            cursor = range.End;

            if (suggestion.Candidate.Kind == IssueKind.Spacing)
            {
                beforeHighlights.Add(range);
                afterHighlights.Add(new TextRange(revisedStart, replacement.Length));
                continue;
            }

            var previous = suggestion.Original;
            var prefix = 0;
            while (prefix < previous.Length && prefix < replacement.Length && previous[prefix] == replacement[prefix])
            {
                prefix++;
            }

            var suffix = 0;
            while (suffix < previous.Length - prefix && suffix < replacement.Length - prefix &&
                   previous[previous.Length - suffix - 1] == replacement[replacement.Length - suffix - 1])
            {
                suffix++;
            }

            beforeHighlights.Add(new TextRange(range.Start + prefix, previous.Length - prefix - suffix));
            afterHighlights.Add(new TextRange(revisedStart + prefix, replacement.Length - prefix - suffix));
        }

        revised.Append(original, cursor, original.Length - cursor);

        // Include the bordering characters for whitespace edits so even a zero-width
        // insertion or deletion stays visible without injecting a marker into the text.
        var after = revised.ToString();
        for (var index = 0; index < suggestions.Count; index++)
        {
            if (suggestions[index].Candidate.Kind == IssueKind.Spacing)
            {
                beforeHighlights[index] = IncludeNeighbors(original, beforeHighlights[index]);
                afterHighlights[index] = IncludeNeighbors(after, afterHighlights[index]);
            }
        }

        return new CueDiff(VisibleParts(original, beforeHighlights), VisibleParts(after, afterHighlights));
    }

    private static TextRange IncludeNeighbors(string text, TextRange range)
    {
        var start = range.Start > 0 && char.IsLetterOrDigit(text[range.Start - 1]) ? range.Start - 1 : range.Start;
        var end = range.End < text.Length && char.IsLetterOrDigit(text[range.End]) ? range.End + 1 : range.End;
        return new TextRange(start, end - start);
    }

    private static List<DiffPart> VisibleParts(string text, List<TextRange> highlights)
    {
        var parts = new List<DiffPart>();
        var source = 0;
        foreach (Match match in AnalysisText.FormatCode().Matches(text))
        {
            AppendVisible(source, match.Index);
            source = match.Index + match.Length;
            if (match.Groups["gap"].Success || match.Groups["speaker"].Success || match.Groups["blank"].Success)
            {
                var visible = match.Value.Equals(@"\h", StringComparison.OrdinalIgnoreCase)
                    ? "\u00a0"
                    : WebUtility.HtmlDecode(PreviewLineBreak().Replace(match.Value, "\n"));
                parts.Add(new DiffPart(visible));
            }
        }

        AppendVisible(source, text.Length);
        return parts;

        void AppendVisible(int start, int end)
        {
            foreach (var highlight in highlights)
            {
                if (highlight.Start >= end)
                {
                    break;
                }

                var markedStart = Math.Max(start, highlight.Start);
                var markedEnd = Math.Min(end, highlight.End);
                if (markedStart >= markedEnd)
                {
                    continue;
                }

                if (markedStart > start)
                {
                    parts.Add(new DiffPart(text[start..markedStart]));
                }

                parts.Add(new DiffPart(text[markedStart..markedEnd], Changed: true));
                start = markedEnd;
            }

            if (start < end)
            {
                parts.Add(new DiffPart(text[start..end]));
            }
        }
    }

    [GeneratedRegex(@"\r\n|[\r\n]|\\n|<br\s*/?\s*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PreviewLineBreak();
}
