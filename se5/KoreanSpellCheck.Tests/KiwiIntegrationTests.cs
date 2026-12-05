using SubtitleEdit.Plugins.Shared;

namespace SubtitleEdit.Plugins.KoreanSpellCheck.Tests;

public sealed class KiwiIntegrationTests
{
    [KiwiFact]
    public void KeepsAmbiguousEndingsWhileCorrectingDependentNounSpacing()
    {
        string[] originals =
        [
            "우리가 네 아버지의 사본을\n끝없이 소유하고 사용할 수 있는데?",
            "책을 읽는데 시간이 걸린다.",
            "갈 수 있는데가 어디야?",
            "그럴 수 있는데 왜 안 해?",
        ];
        string[] expected =
        [
            originals[0],
            "책을 읽는 데 시간이 걸린다.",
            "갈 수 있는 데가 어디야?",
            originals[3],
        ];
        var session = new SpellCheckSession(new PluginRequest
        {
            Subtitle = new PluginSubtitle
            {
                Paragraphs = originals.Select(text => new PluginParagraph { Text = text }).ToList(),
            },
        });

        var response = session.Apply(session.Check(default));
        Assert.Equal(expected, response.Subtitle!.Paragraphs!.Select(paragraph => paragraph.Text));

        var allSuggestions = session.Check(default, excludeAmbiguous: false);
        Assert.Contains(allSuggestions, suggestion => suggestion.Source.ParagraphIndex == 0 && suggestion.Ambiguous);
        var includingAmbiguous = session.Apply(allSuggestions);
        Assert.Equal("우리가 네 아버지의 사본을\n끝없이 소유하고 사용할 수 있는 데?",
            includingAmbiguous.Subtitle!.Paragraphs![0].Text);
    }

    [KiwiFact]
    public void KeepsAmbiguousEndingsAcrossSubtitleLines()
    {
        string[] originals =
        [
            "이게 칼날을 막아서\n비모 목숨을 구했어.&#x20;",
            "- 오!\n- 그래픽은 하나도 없는데,",
            "책을 읽는데 시간이 걸린다.",
            "갈 수 있는데가 어디야?",
        ];
        var session = new SpellCheckSession(new PluginRequest
        {
            Subtitle = new PluginSubtitle
            {
                Paragraphs = originals.Select(text => new PluginParagraph { Text = text }).ToList(),
            },
        });

        var response = session.Apply(session.Check(default));
        Assert.Equal(new[] { originals[0], originals[1], "책을 읽는 데 시간이 걸린다.", "갈 수 있는 데가 어디야?" },
            response.Subtitle!.Paragraphs!.Select(paragraph => paragraph.Text));
        var all = session.Check(default, excludeAmbiguous: false);
        Assert.Contains(all, item => item.Source.ParagraphIndex == 0 && item.Ambiguous);
        Assert.Contains(all, item => item.Source.ParagraphIndex == 1 && item.Ambiguous);
    }

    [KiwiFact]
    public void CombinesTypoAndSpacingAtTheSameWordBoundary()
    {
        var session = new SpellCheckSession(new PluginRequest
        {
            Subtitle = new PluginSubtitle
            {
                Paragraphs =
                [
                    new PluginParagraph { Text = "그떄그시절" },
                    new PluginParagraph { Text = "그때그시절" },
                    new PluginParagraph { Text = "😀 <i>그떄그시절</i>" },
                    new PluginParagraph { Text = "그떄 그시절" },
                ],
            },
        });

        var suggestions = session.Check(default);
        var response = session.Apply(suggestions);
        Assert.Equal(new[] { "그때 그 시절", "그때 그 시절", "😀 <i>그때 그 시절</i>", "그때 그 시절" },
            response.Subtitle!.Paragraphs!.Select(paragraph => paragraph.Text));
        Assert.Contains(suggestions, item => item.Source.ParagraphIndex == 0 && item.Candidate.Kind == IssueKind.Spelling);
        Assert.Equal(2, suggestions.Count(item => item.Source.ParagraphIndex == 0 && item.Candidate.Kind == IssueKind.Spacing));
    }

    [KiwiFact]
    public void ProtectsProperNounsAcrossSubtitleWhileKeepingOtherCorrections()
    {
        var session = new SpellCheckSession(new PluginRequest
        {
            Subtitle = new PluginSubtitle
            {
                Paragraphs =
                [
                    new PluginParagraph { Text = "마셀린을 찾아올게" },
                    new PluginParagraph { Text = "마셀린은 아주 옛날에나 있었어" },
                    new PluginParagraph { Text = "이럿것도" },
                    new PluginParagraph { Text = "오랫만이야!" },
                ],
            },
            SelectedIndices = [1, 2, 3],
        });

        var suggestions = session.Check(default);
        Assert.DoesNotContain(suggestions, item => item.Original == "마셀린");
        Assert.Contains(suggestions, item => item.Original == "이럿" && item.Candidate.Replacement == "이런");
        Assert.Contains(suggestions, item => item.Original == "오랫만" && item.Candidate.Replacement == "오랜만");
        Assert.DoesNotContain(suggestions, item => item.Source.ParagraphIndex == 0);
    }

    [KiwiFact]
    public void CorrectsAnEditDistanceTypoWithFuzzyMatching()
    {
        var session = new SpellCheckSession(new PluginRequest
        {
            Subtitle = new PluginSubtitle { Paragraphs = [new PluginParagraph { Text = "이건 정맣 좋은 생각이야" }] },
        });
        var suggestion = Assert.Single(session.Check(default));
        Assert.Equal("정맣", suggestion.Original);
        Assert.Equal("정말", suggestion.Candidate.Replacement);
    }

    [KiwiFact]
    public void ChecksKoreanWithThePinnedNativeLibraryAndModel()
    {
        (string Original, string Expected, string[] Rules)[] fixtures =
        [
            ("그떄 그시절", "그때 그 시절", ["kiwi.basic-typo", "kiwi.spacing"]),
            ("그때 그 시절", "그때 그 시절", []),
            ("되요. 책를 읽었어", "되요. 책를 읽었어", []),
            ("오랫만이야!", "오랜만이야!", ["kiwi.basic-typo"]),
            ("오랜만이야!", "오랜만이야!", []),
            ("며칠이야?", "며칠이야?", []),
            ("몇일이야?", "몇일이야?", []),
            ("진짜아 고마워!", "진짜아 고마워!", []),
            ("신촌에서 박하랑 만났어.", "신촌에서 박하랑 만났어.", []),
            ("북쪽 숲을 통과하면 도넛 궁전으로 가는길이있습니다.",
                "북쪽 숲을 통과하면 도넛 궁전으로 가는 길이 있습니다.", ["kiwi.spacing", "kiwi.spacing"]),
            ("😀 <i>그떄 그시절</i>\r\n오랫만이야!", "😀 <i>그때 그 시절</i>\r\n오랜만이야!",
                ["kiwi.basic-typo", "kiwi.spacing", "kiwi.basic-typo"]),
            ("<i>그</i>떄", "<i>그</i>떄", []),
            (@"{\i1}그시절{\i0}\N오랫만이야!", @"{\i1}그 시절{\i0}\N오랜만이야!",
                ["kiwi.spacing", "kiwi.basic-typo"]),
            (@"{\p1}m 0 0 l 10 10{\p0}\N오랫만이야!", @"{\p1}m 0 0 l 10 10{\p0}\N오랫만이야!", []),
            ("다 됬어.", "다 됬어.", []),
            ("됐어", "됐어", []),
            ("됐다", "됐다", []),
            ("그시절", "그시절", []), // Outside the selection.
        ];

        var request = new PluginRequest
        {
            Subtitle = new PluginSubtitle
            {
                Paragraphs = fixtures.Select(cue => new PluginParagraph { Text = cue.Original }).ToList(),
            },
            SelectedIndices = Enumerable.Range(0, fixtures.Length - 1).ToList(),
        };

        var session = new SpellCheckSession(request);
        var suggestions = session.Check(default);
        var response = session.Apply(suggestions);
        for (var index = 0; index < fixtures.Length; index++)
        {
            var (original, expected, rules) = fixtures[index];
            Assert.Equal(rules, suggestions.Where(item => item.Source.ParagraphIndex == index)
                .Select(item => item.Candidate.RuleId));
            Assert.Equal(expected, response.Subtitle?.Paragraphs?[index].Text ?? original);
        }
    }

    [KiwiFact]
    public void ChecksAllLinesWhenSubtitleEditSendsEmptySelection()
    {
        var session = new SpellCheckSession(new PluginRequest
        {
            SelectedIndices = [],
            Subtitle = new PluginSubtitle
            {
                Paragraphs =
                [
                    new PluginParagraph { Text = "오랫만이야!" },
                    new PluginParagraph { Text = "그시절" },
                    new PluginParagraph { Text = "오랫만이야!", IsComment = true },
                ],
            },
        });

        var suggestions = session.Check(default);
        Assert.Equal(new[] { 0, 1 }, suggestions.Select(item => item.Source.ParagraphIndex));

        var response = session.Apply([suggestions[1]]);
        Assert.Equal(PluginStatus.Ok, response.Status);
        Assert.Equal(new[] { "오랫만이야!", "그 시절", "오랫만이야!" },
            response.Subtitle!.Paragraphs!.Select(paragraph => paragraph.Text));
    }

    private sealed class KiwiFactAttribute : FactAttribute
    {
        public KiwiFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Kiwi.LibraryVariable)) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Kiwi.ModelVariable)))
            {
                Skip = "Set the local Kiwi library and model paths to run the native integration test.";
            }
        }
    }
}
