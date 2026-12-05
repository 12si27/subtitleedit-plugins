using System.Globalization;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

internal sealed class UiStrings
{
    private static readonly UiStrings Korean = new()
    {
        Title = "한국어 맞춤법 검사기",
        LoadingModel = "한국어 분석 중…",
        LanguageWarningTitle = "한국어 자막이 아닌 것 같습니다",
        LanguageWarningMessage = "검사할 자막에서 한글을 찾지 못했습니다. 계속할까요?",
        Continue = "계속",
        DownloadTitle = "모델 다운로드",
        DownloadQuestion = "Kiwi 엔진과 모델을 다운로드할까요?",
        DownloadSizeFormat = "Kiwi {0} · 약 {1:0} MB",
        DownloadRequired = "Kiwi 엔진 다운로드가 필요합니다.",
        Download = "다운로드",
        NotNow = "나중에",
        DownloadingKiwi = "Kiwi 다운로드 중…",
        InstallingKiwi = "파일 검증 및 압축 해제 중…",
        DownloadProgressFormat = "{0:0.0} / {1:0.0} MB ({2:0}%)",
        DownloadFailed = "Kiwi 다운로드에 실패했습니다. 다시 시도해 주세요.",
        EditHint = "수정안 텍스트를 더블 클릭하여 직접 수정할 수 있습니다.",
        ExcludeAmbiguous = "모호한 교정 제외",
        CreditPluginBy = "Plugin by 12시27분 (",
        SelectAll = "모든 수정 제안 선택",
        Suggestions = "수정 제안",
        FilterAll = "전체",
        ColumnKind = "종류",
        ColumnOriginal = "원문",
        ColumnSuggestion = "수정안",
        NoSubtitlesStatus = "검사할 자막이 없습니다.",
        NoSubtitlesTitle = "검사할 자막이 없습니다",
        NoSubtitlesDescription = "자막을 선택한 뒤 다시 실행해 주세요.",
        NoSuggestionsTitle = "수정 제안이 없습니다",
        NoSuggestionsDescription = "검사 결과가 있으면 이곳에서 원문과 수정안을 비교할 수 있습니다.",
        NoSuggestionsSummaryFormat = "검사한 자막 {0}개에서 수정 제안을 찾지 못했습니다.",
        ResultsSummaryFormat = "{0}줄 중 {1}줄 제안",
        ApplyCountFormat = "적용할 자막 {0}개",
        Cancel = "취소",
        ApplySelected = "선택 적용",
        ApplyRowAutomationFormat = "{0}번 자막 수정 적용",
        EditRowAutomationFormat = "{0}번 자막 수정안 편집",
        CommitRowAutomationFormat = "{0}번 자막 수정안 편집 적용",
        SpellingKind = "맞춤법·오타",
        SpacingKind = "띄어쓰기",
        BothKinds = "맞춤법·오타, 띄어쓰기",
        ErrorTitle = "검사 중 문제가 발생했습니다",
        RequiresSubtitleParagraphs = "자막 항목 정보를 제공하는 Subtitle Edit 5 버전이 필요합니다.",
        MissingLibraryFormat = "Kiwi {0} 라이브러리를 찾을 수 없습니다. {1}에 파일 경로를 지정하세요.",
        UnsupportedPlatform = "Kiwi 연동은 Linux·Windows x64와 macOS arm64·x64를 지원합니다.",
        LibraryVersionMismatchFormat = "Kiwi {0}이 필요합니다. 현재 라이브러리 버전은 {1}입니다.",
        MissingModelFormat = "Kiwi {0} base 모델의 {1} 파일이 없습니다. {2}에 모델 폴더를 지정하세요.",
        ModelHashMismatchFormat = "Kiwi {0} base 모델과 일치하지 않는 파일입니다. ({1})",
        NativeErrorFormat = "Kiwi 검사 오류 · {0}",
        UnknownNativeError = "오류 정보 없음",
        InvalidSuggestionRange = "맞춤법 제안의 원문 범위를 벗어났습니다.",
        AppliedFormat = "한국어 맞춤법 검사 결과를 {0}개 자막에 적용했습니다.",
    };

    private static readonly UiStrings English = new()
    {
        Title = "Korean Spell Check",
        LoadingModel = "Analyzing Korean text…",
        LanguageWarningTitle = "This may not be Korean subtitles",
        LanguageWarningMessage = "No Hangul was found in the subtitles to check. Continue?",
        Continue = "Continue",
        DownloadTitle = "Download Model",
        DownloadQuestion = "Download the Kiwi engine and model now?",
        DownloadSizeFormat = "Kiwi {0} · About {1:0} MB",
        DownloadRequired = "Kiwi needs to be downloaded.",
        Download = "Download",
        NotNow = "Not now",
        DownloadingKiwi = "Downloading Kiwi…",
        InstallingKiwi = "Verifying and extracting files…",
        DownloadProgressFormat = "{0:0.0} / {1:0.0} MB ({2:0}%)",
        DownloadFailed = "Kiwi download failed. Please try again.",
        EditHint = "Double-click suggestion text to edit it.",
        ExcludeAmbiguous = "Exclude ambiguous suggestions",
        CreditPluginBy = "Plugin by 12si27 (",
        SelectAll = "Select all suggestions",
        Suggestions = "Suggestions",
        FilterAll = "All",
        ColumnKind = "Type",
        ColumnOriginal = "Original",
        ColumnSuggestion = "Suggestion",
        NoSubtitlesStatus = "There are no subtitles to check.",
        NoSubtitlesTitle = "No subtitles to check",
        NoSubtitlesDescription = "Select subtitles and run the check again.",
        NoSuggestionsTitle = "No suggestions found",
        NoSuggestionsDescription = "Suggestions will appear here with the original text for comparison.",
        NoSuggestionsSummaryFormat = "Checked {0} subtitles; no suggestions found.",
        ResultsSummaryFormat = "Suggestions on {1} of {0} lines",
        ApplyCountFormat = "Subtitles to apply: {0}",
        Cancel = "Cancel",
        ApplySelected = "Apply selected",
        ApplyRowAutomationFormat = "Apply changes to subtitle {0}",
        EditRowAutomationFormat = "Edit suggestion for subtitle {0}",
        CommitRowAutomationFormat = "Apply edited suggestion for subtitle {0}",
        SpellingKind = "Spelling · typos",
        SpacingKind = "Spacing",
        BothKinds = "Spelling · typos, spacing",
        ErrorTitle = "The check failed",
        RequiresSubtitleParagraphs = "This feature requires a Subtitle Edit 5 version that provides subtitle entries.",
        MissingLibraryFormat = "Kiwi {0} library is missing. Set {1} to the library file path.",
        UnsupportedPlatform = "Kiwi is supported on Linux and Windows x64, and macOS arm64 and x64.",
        LibraryVersionMismatchFormat = "Kiwi {0} is required; the loaded library is version {1}.",
        MissingModelFormat = "Kiwi {0} base model file {1} is missing. Set {2} to the model folder.",
        ModelHashMismatchFormat = "File does not match the Kiwi {0} base model: {1}.",
        NativeErrorFormat = "Kiwi error · {0}",
        UnknownNativeError = "No error details.",
        InvalidSuggestionRange = "A suggestion points outside its original subtitle text.",
        AppliedFormat = "Applied spelling-check results to {0} subtitles.",
    };

    public required string Title { get; init; }
    public required string LoadingModel { get; init; }
    public required string LanguageWarningTitle { get; init; }
    public required string LanguageWarningMessage { get; init; }
    public required string Continue { get; init; }
    public required string DownloadTitle { get; init; }
    public required string DownloadQuestion { get; init; }
    public required string DownloadSizeFormat { get; init; }
    public required string DownloadRequired { get; init; }
    public required string Download { get; init; }
    public required string NotNow { get; init; }
    public required string DownloadingKiwi { get; init; }
    public required string InstallingKiwi { get; init; }
    public required string DownloadProgressFormat { get; init; }
    public required string DownloadFailed { get; init; }
    public required string EditHint { get; init; }
    public required string ExcludeAmbiguous { get; init; }
    public required string CreditPluginBy { get; init; }
    public required string SelectAll { get; init; }
    public required string Suggestions { get; init; }
    public required string FilterAll { get; init; }
    public required string ColumnKind { get; init; }
    public required string ColumnOriginal { get; init; }
    public required string ColumnSuggestion { get; init; }
    public required string NoSubtitlesStatus { get; init; }
    public required string NoSubtitlesTitle { get; init; }
    public required string NoSubtitlesDescription { get; init; }
    public required string NoSuggestionsTitle { get; init; }
    public required string NoSuggestionsDescription { get; init; }
    public required string NoSuggestionsSummaryFormat { get; init; }
    public required string ResultsSummaryFormat { get; init; }
    public required string ApplyCountFormat { get; init; }
    public required string Cancel { get; init; }
    public required string ApplySelected { get; init; }
    public required string ApplyRowAutomationFormat { get; init; }
    public required string EditRowAutomationFormat { get; init; }
    public required string CommitRowAutomationFormat { get; init; }
    public required string SpellingKind { get; init; }
    public required string SpacingKind { get; init; }
    public required string BothKinds { get; init; }
    public required string ErrorTitle { get; init; }
    public required string RequiresSubtitleParagraphs { get; init; }
    public required string MissingLibraryFormat { get; init; }
    public required string UnsupportedPlatform { get; init; }
    public required string LibraryVersionMismatchFormat { get; init; }
    public required string MissingModelFormat { get; init; }
    public required string ModelHashMismatchFormat { get; init; }
    public required string NativeErrorFormat { get; init; }
    public required string UnknownNativeError { get; init; }
    public required string InvalidSuggestionRange { get; init; }
    public required string AppliedFormat { get; init; }

    internal static UiStrings For(string? uiLanguage)
    {
        var language = (uiLanguage ?? string.Empty).Trim().Replace('_', '-');
        return language.StartsWith("Korean", StringComparison.OrdinalIgnoreCase) ||
               language.Equals("ko", StringComparison.OrdinalIgnoreCase) ||
               language.StartsWith("ko-", StringComparison.OrdinalIgnoreCase) ||
               language.StartsWith("한국어", StringComparison.OrdinalIgnoreCase)
            ? Korean
            : English;
    }

    internal string Format(string format, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, format, arguments);

    internal string Reason(SuggestionReason reason) => (ReferenceEquals(this, Korean), reason) switch
    {
        (true, SuggestionReason.Typo) => "오타로 의심되는 표현입니다.",
        (true, SuggestionReason.Particle) => "체언과 뒤따르는 조사는 붙여 씁니다.",
        (true, SuggestionReason.SingleMorpheme) => "하나의 형태소로 분석되어 붙여 쓸 것을 제안합니다.",
        (true, SuggestionReason.DeterminerNoun) => "관형사와 뒤따르는 명사는 띄어 씁니다.",
        (true, SuggestionReason.NounDeterminer) => "명사 뒤에 새로운 관형어가 시작되는 경계입니다.",
        (true, SuggestionReason.EndingNoun) => "관형형 어미와 뒤따르는 명사는 띄어 씁니다.",
        (true, SuggestionReason.Adverb) => "부사와 뒤따르는 말의 경계입니다.",
        (true, SuggestionReason.Auxiliary) => "연결 어미 뒤의 보조 용언을 띄어 쓸 수 있습니다.",
        (true, SuggestionReason.DependentNoun) => "의존 명사와 뒤따르는 용언은 띄어 씁니다.",
        (true, _) => "분석된 어절의 경계를 띄어 쓸 것을 제안합니다.",
        (false, SuggestionReason.Typo) => "This expression may contain a typo.",
        (false, SuggestionReason.Particle) => "A particle is written together with the preceding noun.",
        (false, SuggestionReason.SingleMorpheme) => "The text was analyzed as a single morpheme.",
        (false, SuggestionReason.DeterminerNoun) => "A determiner is separated from the following noun.",
        (false, SuggestionReason.NounDeterminer) => "A new modifier begins after the noun.",
        (false, SuggestionReason.EndingNoun) => "A noun is separated from the preceding modifier ending.",
        (false, SuggestionReason.Adverb) => "This is a boundary between an adverb and the following word.",
        (false, SuggestionReason.Auxiliary) => "An auxiliary verb may be separated from the preceding ending.",
        (false, SuggestionReason.DependentNoun) => "A dependent noun is separated from the following verb.",
        _ => "A space is suggested at the analyzed word boundary.",
    };

    internal string ReasonHeading => ReferenceEquals(this, Korean) ? "제안 사유" : "Suggestion details";
    internal string OriginalSuggestionsNote => ReferenceEquals(this, Korean)
        ? "직접 수정하기 전 제안 기준" : "Based on the original suggestions";
}
