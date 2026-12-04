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
