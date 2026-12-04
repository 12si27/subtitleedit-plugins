using SubtitleEdit.Plugins.Shared;

namespace SubtitleEdit.Plugins.KoreanSpellCheck.Tests;

public sealed class SpellCheckTests
{
    [Theory]
    [InlineData("됬어", "됐어")]
    [InlineData("됬다", "됐다")]
    [InlineData("됬습니다", "됐습니다")]
    [InlineData("됬다고", "됐다고")]
    public void CorrectsOnlyTheTargetPastTenseWord(string original, string expected)
    {
        var rule = Assert.Single(CorrectionRules.Spelling($"다 {original}!"));
        Assert.Equal("ko.dwaet-past", rule.RuleId);
        Assert.Equal(IssueKind.Spelling, rule.Kind);
        Assert.Equal(new TextRange(2, original.Length), rule.Range);
        Assert.Equal(expected, rule.Replacement);
    }

    [Theory]
    [InlineData("됐.")]
    [InlineData("됐어")]
    [InlineData("됐다")]
    [InlineData("됐습니다")]
    [InlineData("됐다고")]
    [InlineData("안됬어")]
    [InlineData("됬다가")]
    [InlineData("됬어요")]
    [InlineData("A됬어")]
    public void LeavesCorrectAndNonStandaloneFormsAlone(string text)
    {
        Assert.Empty(CorrectionRules.Spelling(text));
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

    [Theory]
    [InlineData("책를", "책", "를", "을")]
    [InlineData("사과을", "사과", "을", "를")]
    [InlineData("책을", "책", "을", null)]
    [InlineData("사과를", "사과", "를", null)]
    public void RequiresObjectParticleAndChoosesItByBatchim(string text, string noun, string particle, string? expected)
    {
        Morpheme stem = new(0, noun.Length, noun, "NNG", 0, 0);
        var token = new Morpheme(noun.Length, 1, particle, "JKO", 0, 0);
        var rules = CorrectionRules.Grammar(text, [stem, token]);
        if (expected is null)
        {
            Assert.Empty(rules);
        }
        else
        {
            var rule = Assert.Single(rules);
            Assert.Equal("ko.object-particle", rule.RuleId);
            Assert.Equal(expected, rule.Replacement);
            Assert.Equal(new TextRange(noun.Length, 1), rule.Range);
        }

        Assert.Empty(CorrectionRules.Grammar(text, [stem, token with { Tag = "NNG" }]));
    }

    [Fact]
    public void SpacingCannotSplitCorrectedMorphemeOrReconstructText()
    {
        Morpheme[] tokens =
        [
            new(0, 2, "그때", "NNG", 0, 1.5f),
            new(3, 1, "그", "MM", 0, 0),
            new(4, 2, "시절", "NNG", 0, 0),
        ];

        var typo = Assert.Single(CorrectionRules.KiwiTypos("그떄 그시절", tokens));
        Assert.Equal("그때", typo.Replacement);
        var spacing = Assert.Single(CorrectionRules.Spacing("그떄 그시절", "그 떄 그 시절", tokens));
        Assert.Equal(new TextRange(4, 0), spacing.Range);
        Assert.Empty(CorrectionRules.Spacing("그떄 그시절", "그때 그 시절", tokens));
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

    private static Suggestion CreateSuggestion(int index, TextRange range, string original, string replacement) =>
        new(new Candidate("test", IssueKind.Spelling, range, replacement, ""), new SourceRange(index, range),
            original, original, 0);
}
