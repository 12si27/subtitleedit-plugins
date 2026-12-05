using SubtitleEdit.Plugins.Shared;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

internal sealed record Suggestion(Candidate Candidate, SourceRange Source, string Original, bool Ambiguous = false);

internal sealed class SpellCheckSession
{
    private readonly PluginRequest _request;
    private readonly List<PluginParagraph> _paragraphs;
    private readonly int[] _selection;
    private readonly UiStrings _strings;

    internal SpellCheckSession(PluginRequest request) : this(request, UiStrings.For(request.UiLanguage))
    {
    }

    internal SpellCheckSession(PluginRequest request, UiStrings strings)
    {
        _request = request;
        _strings = strings;
        _paragraphs = request.Subtitle.Paragraphs
            ?? throw new InvalidOperationException(_strings.RequiresSubtitleParagraphs);
        // SE clears selectedIndices when the user chooses All lines.
        _selection = request.SelectedIndices.Count == 0
            ? Enumerable.Range(0, _paragraphs.Count).ToArray()
            : request.SelectedIndices.Where(index => index >= 0 && index < _paragraphs.Count)
                .Distinct().Order().ToArray();
    }

    internal int SelectedCount => _selection.Length;

    internal bool HasNonKoreanTextOnly()
    {
        var hasLetters = false;
        foreach (var index in _selection)
        {
            var paragraph = _paragraphs[index];
            if (paragraph.IsComment)
            {
                continue;
            }

            foreach (var analysis in AnalysisText.FromCue(index, paragraph.Text))
            {
                foreach (var character in analysis.Text)
                {
                    if (KiwiCandidates.IsHangul(character))
                    {
                        return false;
                    }

                    hasLetters |= char.IsLetter(character);
                }
            }
        }

        return hasLetters;
    }

    internal List<Suggestion> Check(CancellationToken cancellationToken, bool excludeAmbiguous = true)
    {
        var suggestions = new List<Suggestion>();
        if (_selection.Length == 0)
        {
            return suggestions;
        }

        using var kiwi = new Kiwi(_strings);
        var selected = _selection.ToHashSet();
        var protectedNames = new HashSet<string>(StringComparer.Ordinal);
        var analyses = new List<(AnalysisText Text, List<Morpheme> BasicTokens)>();
        for (var index = 0; index < _paragraphs.Count; index++)
        {
            var paragraph = _paragraphs[index];
            if (paragraph.IsComment)
            {
                continue;
            }

            foreach (var analysis in AnalysisText.FromCue(index, paragraph.Text))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (analysis.Text.Any(KiwiCandidates.IsHangul))
                {
                    var basic = kiwi.Analyze(analysis.Text, fuzzy: false);
                    foreach (var token in basic)
                    {
                        if (token.Tag == "NNP" && token.TypoCost == 0 && token.Length > 0 &&
                            token.Start >= 0 && token.End <= analysis.Text.Length &&
                            token.Form.All(KiwiCandidates.IsHangul) &&
                            analysis.Text.AsSpan(token.Start, token.Length).SequenceEqual(token.Form))
                        {
                            protectedNames.Add(token.Form);
                        }
                    }

                    if (selected.Contains(index))
                        analyses.Add((analysis, basic));
                }
            }
        }

        foreach (var (analysis, basic) in analyses)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CheckText(kiwi, analysis, basic, protectedNames, suggestions, excludeAmbiguous);
        }

        return suggestions;
    }

    private static void CheckText(Kiwi kiwi, AnalysisText analysis, IReadOnlyList<Morpheme> basic,
        HashSet<string> protectedNames, List<Suggestion> suggestions, bool excludeAmbiguous)
    {
        var text = analysis.Text;
        var tokens = kiwi.Analyze(text);
        var basicTypos = KiwiCandidates.Typos(text, basic).ToHashSet();
        var candidates = KiwiCandidates.Typos(text, tokens)
            .Where(candidate => basicTypos.Contains(candidate) ||
                !protectedNames.Contains(text.Substring(candidate.Range.Start, candidate.Range.Length)))
            .Concat(KiwiCandidates.Spacing(text, kiwi.Space(text)));

        var filtered = KiwiCandidates.Filter(text, tokens, candidates).ToList();
        // An ending can also span a boundary analyzed as an ending followed by
        // a verb, as well as one analyzed as a modifier and dependent noun.
        var ambiguousBoundaries = filtered.Where(candidate => candidate.Kind == IssueKind.Spacing &&
            candidate.Range.Length == 0 &&
            ((tokens.Any(token => token.End == candidate.Range.Start && token.Tag == "ETM") &&
              tokens.Any(token => token.Start == candidate.Range.Start && token.Tag == "NNB")) ||
             (tokens.Any(token => token.End == candidate.Range.Start && token.Tag is "EC" or "EF") &&
              tokens.Any(token => token.Start == candidate.Range.Start &&
                  (token.Tag.StartsWith("VV", StringComparison.Ordinal) || token.Tag.StartsWith("VA", StringComparison.Ordinal))))))
            .Select(candidate => candidate.Range.Start).ToHashSet();
        if (ambiguousBoundaries.Count > 0)
        {
            var alternatives = kiwi.AnalyzeAlternatives(text, 10);
            ambiguousBoundaries.RemoveWhere(boundary =>
            {
                var right = tokens.FirstOrDefault(token => token.Start == boundary && token.Tag == "NNB");
                // A subtitle ending at punctuation often lacks the rest of a
                // spoken sentence; retain less dominant ending analyses there.
                var trailing = right is not null ? text[right.End..].TrimStart() : string.Empty;
                var maxScoreGap = right is not null && (trailing.Length == 0 || char.IsPunctuation(trailing[0]))
                    ? 6.0f : 3.0f;
                return !KiwiCandidates.HasPlausibleEndingAcrossBoundary(alternatives, boundary, maxScoreGap);
            });
        }

        var accepted = new List<Suggestion>();
        foreach (var candidate in filtered)
        {
            var ambiguous = candidate.Kind == IssueKind.Spacing && candidate.Range.Length == 0 &&
                ambiguousBoundaries.Contains(candidate.Range.Start);
            if (ambiguous && excludeAmbiguous) continue;
            if (analysis.ToSource(candidate.Range) is not { } source ||
                accepted.Any(previous => previous.Source.Range.ConflictsWith(source.Range)))
            {
                continue;
            }

            accepted.Add(new Suggestion(candidate, source, text.Substring(candidate.Range.Start, candidate.Range.Length), ambiguous));
        }

        suggestions.AddRange(accepted.OrderBy(suggestion => suggestion.Source.Range.Start));
    }

    internal PluginResponse Apply(
        IEnumerable<Suggestion> selected,
        IReadOnlyDictionary<int, string>? editedParagraphs = null)
    {
        var edits = editedParagraphs?
            .Where(item => item.Key >= 0 && item.Key < _paragraphs.Count &&
                           Array.BinarySearch(_selection, item.Key) >= 0)
            .ToDictionary(item => item.Key, item => item.Value)
            ?? new Dictionary<int, string>();
        var groups = selected.Where(suggestion => Array.BinarySearch(_selection, suggestion.Source.ParagraphIndex) >= 0)
            .GroupBy(suggestion => suggestion.Source.ParagraphIndex);
        var output = _paragraphs.ToList();
        var changedParagraphs = 0;
        foreach (var group in groups)
        {
            if (edits.ContainsKey(group.Key))
            {
                continue;
            }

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
            }

            if (applied.Count > 0)
            {
                output[group.Key] = paragraph.Clone();
                output[group.Key].Text = updated;
                changedParagraphs++;
            }
        }

        foreach (var (index, text) in edits)
        {
            if (string.Equals(_paragraphs[index].Text, text, StringComparison.Ordinal))
            {
                continue;
            }

            output[index] = _paragraphs[index].Clone();
            output[index].Text = text;
            changedParagraphs++;
        }

        return changedParagraphs == 0 ? new PluginResponse() : new PluginResponse
        {
            Status = PluginStatus.Ok,
            Message = _strings.Format(_strings.AppliedFormat, changedParagraphs),
            UndoDescription = "Korean Spell Check",
            Subtitle = new PluginSubtitle
            {
                Format = _request.Subtitle.Format,
                Paragraphs = output,
            },
        };
    }
}
