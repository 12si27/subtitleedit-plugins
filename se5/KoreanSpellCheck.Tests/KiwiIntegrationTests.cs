using SubtitleEdit.Plugins.Shared;

namespace SubtitleEdit.Plugins.KoreanSpellCheck.Tests;

public sealed class KiwiIntegrationTests
{
    [KiwiFact]
    public void ChecksKoreanWithThePinnedNativeLibraryAndModel()
    {
        (string Original, string Expected, string[] Rules)[] fixtures =
        [
            ("그떄 그시절", "그때 그 시절", ["kiwi.basic-typo", "kiwi.spacing"]),
            ("그때 그 시절", "그때 그 시절", []),
            ("되요. 책를 읽었어", "돼요. 책을 읽었어", ["ko.dwaeyo", "ko.object-particle"]),
            ("돼요. 책을 읽었어", "돼요. 책을 읽었어", []),
            ("사과을 먹었어", "사과를 먹었어", ["ko.object-particle"]),
            ("사과를 먹었어", "사과를 먹었어", []),
            ("오랫만이야!", "오랜만이야!", ["kiwi.basic-typo"]),
            ("오랜만이야!", "오랜만이야!", []),
            ("며칠이야?", "며칠이야?", []),
            ("몇일이야?", "몇일이야?", []), // Kiwi would insert a misleading space here.
            ("'되요'라는 표기", "'되요'라는 표기", []),
            ("떡볶이 맛있엉", "떡볶이 맛있엉", []),
            ("진짜아 고마워!", "진짜아 고마워!", []),
            ("신촌에서 박하랑 만났어.", "신촌에서 박하랑 만났어.", []),
            ("Subtitle Edit에서 열었어.", "Subtitle Edit에서 열었어.", []),
            ("😀 <i>그떄 그시절</i>\r\n되요.", "😀 <i>그때 그 시절</i>\r\n돼요.",
                ["kiwi.basic-typo", "kiwi.spacing", "ko.dwaeyo"]),
            ("<i>그</i>떄", "<i>그</i>떄", []),
            (@"{\i1}책를 읽었어{\i0}\N- 되요.", @"{\i1}책을 읽었어{\i0}\N- 돼요.",
                ["ko.object-particle", "ko.dwaeyo"]),
            (@"{\p1}m 0 0 l 10 10{\p0}\N되요", @"{\p1}m 0 0 l 10 10{\p0}\N되요", []),
            ("다 됬어.", "다 됐어.", ["ko.dwaet-past"]),
            ("다 됬다.", "다 됐다.", ["ko.dwaet-past"]),
            ("다 됬습니다.", "다 됐습니다.", ["ko.dwaet-past"]),
            ("이제 끝났으니까 됬다고 해.", "이제 끝났으니까 됐다고 해.", ["ko.dwaet-past"]),
            ("됐.", "됐.", []),
            ("됐어", "됐어", []),
            ("됐다", "됐다", []),
            ("다 됐습니다.", "다 됐습니다.", []),
            ("됐다고 했잖아.", "됐다고 했잖아.", []),
            ("<i>됬어</i>", "<i>됐어</i>", ["ko.dwaet-past"]),
            ("됬<i>어</i>", "됬<i>어</i>", []),
            ("책를 읽었어", "책를 읽었어", []), // Outside the selection.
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

        Assert.Equal("되요.", Assert.Single(suggestions, item =>
            item.Source.ParagraphIndex == 2 && item.Candidate.RuleId == "ko.dwaeyo").Sentence);
    }

    [KiwiFact]
    public void RecordsKnownSpellingGapsAndTheirCorrectCounterparts()
    {
        (string Error, string Correct)[] gaps =
        [
            ("몇일이야?", "며칠이야?"),
            ("어의없어.", "어이없어."),
            ("설겆이했어?", "설거지했어?"),
            ("금새 돌아올게.", "금세 돌아올게."),
            ("궂이 그럴 필요는 없어.", "굳이 그럴 필요는 없어."),
            ("내일 뵈요.", "내일 봬요."),
        ];

        var paragraphs = gaps.SelectMany(gap => new[] { gap.Error, gap.Correct })
            .Select(text => new PluginParagraph { Text = text }).ToList();
        var session = new SpellCheckSession(new PluginRequest
        {
            Subtitle = new PluginSubtitle { Paragraphs = paragraphs },
            SelectedIndices = Enumerable.Range(0, paragraphs.Count).ToList(),
        });

        // Update the error cases when a rule can correct them. Keep the controls free of suggestions.
        Assert.Empty(session.Check(default));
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
