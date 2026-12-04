using System.Text;
using System.Text.RegularExpressions;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

internal readonly record struct TextRange(int Start, int Length)
{
    internal int End => Start + Length;

    internal bool ConflictsWith(TextRange other) =>
        Start == other.Start || (Start < other.End && other.Start < End);
}

internal readonly record struct SourceRange(int ParagraphIndex, TextRange Range);

internal sealed partial class AnalysisText
{
    private readonly List<SourceRun> _runs;

    private AnalysisText(string text, List<SourceRun> runs)
    {
        Text = text;
        _runs = runs;
    }

    internal string Text { get; }

    // A run maps contiguous visible text to a single cue. Synthetic spaces and
    // text interrupted by markup cannot be written back as one source range.
    private readonly record struct SourceRun(int AnalysisStart, SourceRange Source);

    internal SourceRange? ToSource(TextRange range)
    {
        foreach (var run in _runs)
        {
            var relative = range.Start - run.AnalysisStart;
            if (relative >= 0 && range.End <= run.AnalysisStart + run.Source.Range.Length &&
                (range.Length > 0 || (relative > 0 && relative < run.Source.Range.Length)))
            {
                return new SourceRange(run.Source.ParagraphIndex,
                    new TextRange(run.Source.Range.Start + relative, range.Length));
            }
        }

        return null;
    }

    internal static IEnumerable<AnalysisText> FromCue(int index, string original)
    {
        if (original.Contains('\0'))
        {
            yield break;
        }

        var text = new StringBuilder();
        var runs = new List<SourceRun>();
        var sourceStart = 0;
        var formatCodes = FormatCode().Matches(original);
        foreach (Match match in formatCodes)
        {
            if (match.Groups["override"].Success && DrawingMode().IsMatch(match.Value))
            {
                // Drawing commands can extend across physical lines and override blocks.
                yield break;
            }
        }

        foreach (Match match in formatCodes)
        {
            AppendVisible(sourceStart, match.Index);
            sourceStart = match.Index + match.Length;
            if (match.Groups["speaker"].Success || match.Groups["blank"].Success)
            {
                if (runs.Count > 0)
                {
                    yield return new AnalysisText(text.ToString(), runs);
                }

                text.Clear();
                runs = new List<SourceRun>();
            }
            else if (match.Groups["gap"].Success)
            {
                text.Append(' ');
            }
        }

        AppendVisible(sourceStart, original.Length);
        if (runs.Count > 0)
        {
            yield return new AnalysisText(text.ToString(), runs);
        }

        void AppendVisible(int start, int end)
        {
            if (start < end)
            {
                runs.Add(new SourceRun(text.Length, new SourceRange(index, new TextRange(start, end - start))));
                text.Append(original, start, end - start);
            }
        }
    }

    [GeneratedRegex("""
        (?<blank> (?>\r\n|[\r\n]|\\[Nn]|<br\s*/?\s*>) [\t ]* (?:\r\n|[\r\n]|\\[Nn]|<br\s*/?\s*>) )
        | (?<speaker> (?:\r\n|[\r\n]|\\[Nn]|<br\s*/?\s*>) (?= [\t ]* (?: [-–—][\t ] | [\p{L}\p{N}_]{1,24}:[\t ] ) ) )
        | (?<gap> \r\n | [\r\n] | \\[Nnh] | <br\s*/?\s*> | &(?:\#[0-9]+|\#x[0-9a-f]+|[a-z]+); )
        | (?<override> \{[^{}\r\n]*\} )
        | <(?: [^<>"'\r\n] | "[^"\r\n]*" | '[^'\r\n]*' )+>
        """, RegexOptions.IgnorePatternWhitespace | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    internal static partial Regex FormatCode();

    [GeneratedRegex(@"\\p0*[1-9]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DrawingMode();
}
