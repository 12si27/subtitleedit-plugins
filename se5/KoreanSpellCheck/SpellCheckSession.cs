using SubtitleEdit.Plugins.Shared;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

internal sealed record Suggestion(Candidate Candidate, SourceRange Source, string Original,
    string Sentence, int SentenceOffset);

internal sealed class SpellCheckSession
{
    private readonly PluginRequest _request;
    private readonly List<PluginParagraph> _paragraphs;
    private readonly int[] _selection;

    internal SpellCheckSession(PluginRequest request)
    {
        _request = request;
        _paragraphs = request.Subtitle.Paragraphs
            ?? throw new InvalidOperationException("자막 항목 정보를 제공하는 Subtitle Edit 5 버전이 필요합니다.");
        _selection = request.SelectedIndices.Where(index => index >= 0 && index < _paragraphs.Count)
            .Distinct().Order().ToArray();
    }

    internal int SelectedCount => _selection.Length;

    internal List<Suggestion> Check(CancellationToken cancellationToken)
    {
        var suggestions = new List<Suggestion>();
        if (_selection.Length == 0)
        {
            return suggestions;
        }

        using var kiwi = new Kiwi();
        foreach (var index in _selection)
        {
            var paragraph = _paragraphs[index];
            if (paragraph.IsComment)
            {
                continue;
            }

            foreach (var analysis in AnalysisText.FromCue(index, paragraph.Text))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (analysis.Text.Any(CorrectionRules.IsHangul))
                {
                    CheckText(kiwi, analysis, suggestions);
                }
            }
        }

        return suggestions;
    }

    private static void CheckText(Kiwi kiwi, AnalysisText analysis, List<Suggestion> suggestions)
    {
        var text = analysis.Text;
        var corrected = kiwi.Analyze(text, correctTypos: true);
        var literal = kiwi.Analyze(text, correctTypos: false);
        var sentences = literal.Where(token => token.Sentence >= 0 && token.Start >= 0 && token.End <= text.Length)
            .GroupBy(token => token.Sentence)
            .Select(group => new TextRange(group.Min(token => token.Start),
                group.Max(token => token.End) - group.Min(token => token.Start))).ToArray();

        // Prefer specific rule explanations and use the typo analysis to
        // identify spacing boundaries without splitting a corrected morpheme.
        var candidates = CorrectionRules.Spelling(text)
            .Concat(CorrectionRules.Grammar(text, corrected))
            .Concat(CorrectionRules.Grammar(text, literal))
            .Concat(CorrectionRules.KiwiTypos(text, corrected))
            .Concat(CorrectionRules.Spacing(text, kiwi.Space(text), corrected));

        var accepted = new List<Suggestion>();
        foreach (var candidate in candidates)
        {
            if (analysis.ToSource(candidate.Range) is not { } source ||
                accepted.Any(previous => previous.Source.Range.ConflictsWith(source.Range)))
            {
                continue;
            }

            var sentence = sentences.FirstOrDefault(range =>
                range.Start <= candidate.Range.Start && range.End >= candidate.Range.End);
            if (sentence.Length == 0)
            {
                sentence = new TextRange(0, text.Length);
            }

            accepted.Add(new Suggestion(candidate, source, text.Substring(candidate.Range.Start, candidate.Range.Length),
                text.Substring(sentence.Start, sentence.Length), candidate.Range.Start - sentence.Start));
        }

        suggestions.AddRange(accepted.OrderBy(suggestion => suggestion.Source.Range.Start));
    }

    internal PluginResponse Apply(IEnumerable<Suggestion> selected)
    {
        var groups = selected.Where(suggestion => Array.BinarySearch(_selection, suggestion.Source.ParagraphIndex) >= 0)
            .GroupBy(suggestion => suggestion.Source.ParagraphIndex);
        var output = _paragraphs.ToList();
        var count = 0;
        foreach (var group in groups)
        {
            var paragraph = _paragraphs[group.Key];
            var updated = paragraph.Text;
            var applied = new List<TextRange>();
            foreach (var suggestion in group.OrderByDescending(item => item.Source.Range.Start))
            {
                var range = suggestion.Source.Range;
                if (range.Start < 0 || range.Length < 0 || range.End > paragraph.Text.Length ||
                    !paragraph.Text.AsSpan(range.Start, range.Length).SequenceEqual(suggestion.Original) ||
                    applied.Any(previous => previous.ConflictsWith(range)))
                {
                    continue;
                }

                updated = updated.Remove(range.Start, range.Length).Insert(range.Start, suggestion.Candidate.Replacement);
                applied.Add(range);
                count++;
            }

            if (applied.Count > 0)
            {
                output[group.Key] = paragraph.Clone();
                output[group.Key].Text = updated;
            }
        }

        return count == 0 ? new PluginResponse() : new PluginResponse
        {
            Status = PluginStatus.Ok,
            Message = $"한국어 맞춤법 검사 제안 {count}개를 적용했습니다.",
            UndoDescription = "Korean Spell Check",
            Subtitle = new PluginSubtitle
            {
                Format = _request.Subtitle.Format,
                Paragraphs = output,
            },
        };
    }
}
