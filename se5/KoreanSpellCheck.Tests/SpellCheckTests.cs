using Avalonia;
using Avalonia.Platform;
using SubtitleEdit.Plugins.Shared;

namespace SubtitleEdit.Plugins.KoreanSpellCheck.Tests;

public sealed class SpellCheckTests
{
    [Fact]
    public void ExplainsAcceptedSpacingFromTheAnalyzedBoundary()
    {
        var tokens = new[] { new Morpheme(0, 1, "그", "MM", 0), new Morpheme(1, 2, "시절", "NNG", 0) };
        var suggestion = Assert.Single(KiwiCandidates.Filter("그시절", tokens, KiwiCandidates.Spacing("그시절", "그 시절")));
        Assert.Equal(SuggestionReason.DeterminerNoun, suggestion.Reason);
        Assert.Equal("그 · 시절", suggestion.Context);
        Assert.Contains("관형사", UiStrings.For("ko").Reason(suggestion.Reason));
    }

    [Fact]
    public void MixedSuggestionsAppearInBothCategoryFilters()
    {
        var typo = CreateSuggestion(0, new TextRange(0, 2), "그떄", "그때");
        var spacing = new Suggestion(new Candidate("spacing", IssueKind.Spacing, new TextRange(2, 0), " "),
            new SourceRange(0, new TextRange(2, 0)), "");
        var mixed = new SuggestionRow(0, "그떄야", [typo, spacing], "SubRip", UiStrings.For("ko"), () => { });
        var spelling = new SuggestionRow(0, "그떄야", [typo], "SubRip", UiStrings.For("ko"), () => { });

        Assert.True(mixed.MatchesFilter("spelling"));
        Assert.True(mixed.MatchesFilter("spacing"));
        Assert.True(spelling.MatchesFilter("spelling"));
        Assert.False(spelling.MatchesFilter("spacing"));
        Assert.True(spelling.MatchesFilter("all"));
    }

    [Fact]
    public void EditedPreviewKeepsOrRecalculatesHighlights()
    {
        var suggestion = CreateSuggestion(0, new TextRange(0, 2), "그떄", "그때");
        var row = new SuggestionRow(0, "그떄 왔어", [suggestion], "SubRip", UiStrings.For("ko"), () => { });

        row.SetEditedText("그때 왔어");
        Assert.Null(row.EditedText);
        Assert.Equal(row.Diff.After, row.CurrentDiff.After);

        row.SetEditedText("그때 갔어");
        var diff = row.CurrentDiff;
        Assert.Equal("그떄 왔어", string.Concat(diff.Before.Select(part => part.Text)));
        Assert.Equal("그때 갔어", string.Concat(diff.After.Select(part => part.Text)));
        Assert.Contains(diff.Before, part => part.Changed && part.Text.Contains('왔'));
        Assert.Contains(diff.After, part => part.Changed && part.Text.Contains('갔'));

        row.SetEditedText("그떄 왔어");
        Assert.DoesNotContain(row.CurrentDiff.After, part => part.Changed);
    }

    [Fact]
    public void SortingKeepsSelectionAndEditedTextAndUsesNumericLineOrder()
    {
        var strings = UiStrings.For("en");
        var first = new SuggestionRow(1, "z", [CreateSuggestion(1, new TextRange(0, 1), "z", "b")], "SubRip", strings, () => { });
        var second = new SuggestionRow(10, "a", [CreateSuggestion(10, new TextRange(0, 1), "a", "c")], "SubRip", strings, () => { });
        first.Checked = false;
        second.SetEditedText("a edited");

        Assert.Equal(new[] { 1, 10 }, SuggestionRow.Sort([second, first], "number", false).Select(row => row.ParagraphIndex));
        Assert.Equal(new[] { 10, 1 }, SuggestionRow.Sort([first, second], "original", false).Select(row => row.ParagraphIndex));
        Assert.Equal(new[] { 10, 1 }, SuggestionRow.Sort([first, second], "suggestion", false).Select(row => row.ParagraphIndex));
        Assert.False(first.Checked);
        Assert.Equal("a edited", second.EditorText);
    }

    [Fact]
    public void WindowPlacementFitsCurrentScreenAndScaling()
    {
        var screen = new Screen(2, new PixelRect(0, 0, 1920, 1080), new PixelRect(0, 0, 1920, 1040), true);
        var placement = new WindowPlacement(3000, 2000, 1500, 1000).Fit([screen]);

        Assert.NotNull(placement);
        Assert.Equal(960, placement.Width);
        Assert.Equal(520, placement.Height);
        Assert.Equal(0, placement.X);
        Assert.Equal(0, placement.Y);
        Assert.Null(new WindowPlacement(0, 0, double.NaN, 500).Fit([screen]));
    }

    [Theory]
    [InlineData("Hello there", true)]
    [InlineData("こんにちは", true)]
    [InlineData("Hello 안녕", false)]
    [InlineData("123 !?", false)]
    [InlineData("<i>안녕</i>", false)]
    [InlineData("{\\font한글}Hello", true)]
    public void WarnsOnlyWhenSelectedTextHasLettersButNoHangul(string text, bool expected)
    {
        var session = new SpellCheckSession(new PluginRequest
        {
            Subtitle = new PluginSubtitle { Paragraphs = [new PluginParagraph { Text = text }, new PluginParagraph { Text = "안녕" }] },
            SelectedIndices = [0],
        });

        Assert.Equal(expected, session.HasNonKoreanTextOnly());
    }

    [Theory]
    [InlineData("Korean")]
    [InlineData("ko")]
    [InlineData("ko-KR")]
    [InlineData("ko_KR")]
    [InlineData("한국어")]
    public void SelectsKoreanStringsForKoreanLanguageNames(string language)
    {
        var strings = UiStrings.For(language);

        Assert.Equal("한국어 맞춤법 검사기", strings.Title);
        Assert.Equal("취소", strings.Cancel);
    }

    [Fact]
    public void DefaultsToEnglishForOtherOrMissingLanguages()
    {
        Assert.Equal("Korean Spell Check", UiStrings.For("en-US").Title);
        Assert.Equal("Korean Spell Check", UiStrings.For(null).Title);
    }

    [Fact]
    public void NotifiesBoundCheckboxesWhenCheckedStateChanges()
    {
        var notifications = new List<string?>();
        var selectionChanges = 0;
        var suggestion = new Suggestion(
            new Candidate("test", IssueKind.Spelling, new TextRange(0, 1), "y"),
            new SourceRange(0, new TextRange(0, 1)),
            "x");
        var row = new SuggestionRow(0, "x", [suggestion], "SubRip", UiStrings.For("Korean"),
            () => selectionChanges++);
        row.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);

        Assert.True(row.Checked);
        row.Checked = false;
        row.Checked = false;

        Assert.False(row.Checked);
        Assert.Equal(nameof(SuggestionRow.Checked), Assert.Single(notifications));
        Assert.Equal(1, selectionChanges);
    }

    [Fact]
    public void EditableRawTextKeepsSubtitleTagsAndLineBreaks()
    {
        var original = @"{\i1}그떄{\i0}\N다음 줄";
        var suggestion = CreateSuggestion(0, new TextRange(5, 2), "그떄", "그때");
        var row = new SuggestionRow(0, original, [suggestion], "Advanced Sub Station Alpha",
            UiStrings.For("Korean"), () => { });

        Assert.Equal(@"{\i1}그때{\i0}\N다음 줄", row.SuggestedText);
        Assert.Equal("{\\i1}그때{\\i0}\n다음 줄", row.EditorText);

        row.SetEditedText("{\\i1}그때 직접 수정{\\i0}\n다음 줄");

        Assert.Equal(@"{\i1}그때 직접 수정{\i0}\N다음 줄", row.EditedText);
    }

    [Fact]
    public void MapsUtf16OffsetsAndRejectsEditsAcrossTagsOrBreaks()
    {
        var analysis = Assert.Single(AnalysisText.FromCue(7, "😀<i>책</i>를\r\n읽었어"));
        Assert.Equal("😀책를 읽었어", analysis.Text);
        Assert.Equal(new SourceRange(7, new TextRange(10, 1)), analysis.ToSource(new TextRange(3, 1)));
        Assert.Null(analysis.ToSource(new TextRange(2, 2)));
        Assert.Null(analysis.ToSource(new TextRange(3, 0)));
        Assert.Null(analysis.ToSource(new TextRange(4, 1)));
    }

    [Fact]
    public void SplitsBeforeAnotherSpeakerAndSkipsAssDrawings()
    {
        Assert.Equal(new[] { "- 되요", "민수: 책를", "안녕." },
            AnalysisText.FromCue(2, @"- 되요\N민수: 책를\N\N안녕.").Select(item => item.Text));
        Assert.Empty(AnalysisText.FromCue(2, @"{\p1}m 0 0 l 10 10{\p0}\N되요"));
    }

    [Fact]
    public void ProjectsKiwiSpacingWithoutChangingOtherCharacters()
    {
        var changes = KiwiCandidates.Spacing("가는길이있습니다.", "가는 길이 있습니다.").ToArray();
        Assert.Equal(new[] { new TextRange(2, 0), new TextRange(4, 0) },
            changes.Select(change => change.Range));
        Assert.All(changes, change => Assert.Equal(" ", change.Replacement));

        var removal = Assert.Single(KiwiCandidates.Spacing("책 을", "책을"));
        Assert.Equal(new TextRange(1, 1), removal.Range);
        Assert.Empty(removal.Replacement);

        Assert.Empty(KiwiCandidates.Spacing("책\t을", "책을"));
        Assert.Empty(KiwiCandidates.Spacing("그떄 그시절", "그때 그 시절"));
    }

    [Fact]
    public void ProjectsOnlyStandaloneKiwiTypoTokens()
    {
        var typo = new Morpheme(0, 2, "그때", "NNG", 1.5f);
        var change = Assert.Single(KiwiCandidates.Typos("그떄", [typo]));
        Assert.Equal(new TextRange(0, 2), change.Range);
        Assert.Equal("그때", change.Replacement);

        Assert.Empty(KiwiCandidates.Typos("그떄", [typo, new Morpheme(1, 1, "떄", "NNG", 0)]));
    }

    [Fact]
    public void ShowsBothSpacingChangesTogetherWithoutAddingPreviewMarkers()
    {
        var diff = CueDiff.Create("봐\r\n<i>가는길이있어요.</i>",
        [
            new Suggestion(new Candidate("kiwi.spacing", IssueKind.Spacing, new TextRange(8, 0), " "),
                new SourceRange(0, new TextRange(8, 0)), ""),
            new Suggestion(new Candidate("kiwi.spacing", IssueKind.Spacing, new TextRange(10, 0), " "),
                new SourceRange(0, new TextRange(10, 0)), ""),
        ]);

        Assert.Equal("봐\n가는길이있어요.", string.Concat(diff.Before.Select(part => part.Text)));
        Assert.Equal("봐\n가는 길이 있어요.", string.Concat(diff.After.Select(part => part.Text)));
        Assert.Equal(new[] { "는길", "이있" }, diff.Before.Where(part => part.Changed).Select(part => part.Text));
        Assert.Equal(new[] { "는 길", "이 있" }, diff.After.Where(part => part.Changed).Select(part => part.Text));
    }

    [Fact]
    public void ApplyUsesOnlySelectedEditsAndKeepsStructuredSubtitle()
    {
        var edited = new PluginParagraph
        {
            Text = "{\\i1}그떄 그시절{\\i0}\r\n- 되요",
            StartMs = 1420, EndMs = 3250, Style = "Speaker", Actor = "KO", Layer = 2,
            Effect = "fx", MarginL = "10", Bookmark = "marker",
        };
        var untouched = new PluginParagraph { Text = "되요" };
        var request = new PluginRequest
        {
            SelectedIndices = [0],
            Subtitle = new PluginSubtitle { Format = "Advanced Sub Station Alpha", Paragraphs = [edited, untouched] },
        };
        var session = new SpellCheckSession(request);
        var typo = CreateSuggestion(0, new TextRange(5, 2), "그떄", "그때");
        var spacing = CreateSuggestion(0, new TextRange(9, 0), "", " ");
        var unselected = CreateSuggestion(1, new TextRange(0, 2), "되요", "돼요");

        Assert.Equal(PluginStatus.Cancelled, session.Apply([]).Status);
        var response = session.Apply([typo, spacing, typo, unselected]);
        Assert.Equal(PluginStatus.Ok, response.Status);
        Assert.Equal("Korean Spell Check", response.UndoDescription);
        Assert.Equal(request.Subtitle.Format, response.Subtitle!.Format);
        var result = response.Subtitle.Paragraphs![0];
        Assert.Equal("{\\i1}그때 그 시절{\\i0}\r\n- 되요", result.Text);
        Assert.Equal("{\\i1}그떄 그시절{\\i0}\r\n- 되요", edited.Text);
        Assert.Same(untouched, response.Subtitle.Paragraphs[1]);
        Assert.Null(response.Subtitle.Header);
        Assert.Equal((edited.StartMs, edited.EndMs, edited.Style, edited.Actor, edited.Layer,
            edited.Effect, edited.MarginL, edited.Bookmark),
            (result.StartMs, result.EndMs, result.Style, result.Actor, result.Layer,
            result.Effect, result.MarginL, result.Bookmark));
    }

    [Fact]
    public void ApplyUsesEditedRawParagraphAndKeepsItsMetadata()
    {
        var paragraph = new PluginParagraph
        {
            Text = @"{\i1}그떄 그시절{\i0}\N다음 줄",
            StartMs = 1420,
            EndMs = 3250,
            Style = "Speaker",
        };
        var session = new SpellCheckSession(new PluginRequest
        {
            SelectedIndices = [0],
            Subtitle = new PluginSubtitle { Paragraphs = [paragraph] },
        });
        var suggestion = CreateSuggestion(0, new TextRange(5, 2), "그떄", "그때");
        var editedText = @"{\i1}그때 직접 수정{\i0}\N다음 줄";

        var response = session.Apply([suggestion], new Dictionary<int, string> { [0] = editedText });

        Assert.Equal(PluginStatus.Ok, response.Status);
        Assert.Equal(editedText, response.Subtitle!.Paragraphs![0].Text);
        Assert.Equal((paragraph.StartMs, paragraph.EndMs, paragraph.Style),
            (response.Subtitle.Paragraphs[0].StartMs, response.Subtitle.Paragraphs[0].EndMs,
                response.Subtitle.Paragraphs[0].Style));
        Assert.Equal(@"{\i1}그떄 그시절{\i0}\N다음 줄", paragraph.Text);
    }

    private static Suggestion CreateSuggestion(int index, TextRange range, string original, string replacement) =>
        new(new Candidate("test", IssueKind.Spelling, range, replacement), new SourceRange(index, range), original);

    [Fact]
    public void InvalidExplicitSelectionDoesNotBecomeAllLines()
    {
        var session = new SpellCheckSession(new PluginRequest
        {
            SelectedIndices = [-1, 1],
            Subtitle = new PluginSubtitle { Paragraphs = [new PluginParagraph { Text = "되요" }] },
        });

        Assert.Equal(0, session.SelectedCount);
        Assert.Empty(session.Check(default));
        var suggestion = CreateSuggestion(0, new TextRange(0, 2), "되요", "돼요");
        Assert.Equal(PluginStatus.Cancelled, session.Apply([suggestion]).Status);
    }
}
