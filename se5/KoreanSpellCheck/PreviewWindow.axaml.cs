using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using SubtitleEdit.Plugins.Shared;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

public partial class PreviewWindow : Window
{
    private readonly PluginRequest _request;
    private readonly CancellationTokenSource _cancellation = new();
    private SpellCheckSession? _session;
    private List<SuggestionRow> _rows = new();
    private bool _closed;

    public PreviewWindow() : this(new PluginRequest()) { }

    internal PreviewWindow(PluginRequest request)
    {
        _request = request;
        InitializeComponent();
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        this.BringToForeground();
        try
        {
            var session = new SpellCheckSession(_request);
            _session = session;
            if (session.SelectedCount == 0)
            {
                Status.Text = "검사할 자막 항목을 선택한 뒤 다시 실행하세요.";
                Results.IsVisible = false;
                return;
            }

            var suggestions = await Task.Run(() => session.Check(_cancellation.Token));
            if (_closed)
            {
                return;
            }

            _rows = suggestions.Select(item => new SuggestionRow(item, UpdateSelection)).ToList();
            Status.Text = _rows.Count == 0 ? $"선택한 자막 {session.SelectedCount}개에서 수정 제안을 찾지 못했습니다."
                : $"선택한 자막 {session.SelectedCount}개 · 수정 제안 {_rows.Count}개";
            Results.IsVisible = _rows.Count > 0;
            Results.ItemsSource = _rows;
            Results.SelectedIndex = _rows.Count > 0 ? 0 : -1;
            UpdateSelection();
        }
        catch (OperationCanceledException) when (_closed)
        {
        }
        catch (Exception exception)
        {
            if (!_closed)
            {
                Status.Text = exception.Message;
                Results.IsVisible = false;
            }
        }
        finally
        {
            _cancellation.Dispose();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        // Only cancel while the check is still pending.
        if (_session is not null && Results.ItemsSource is null && Results.IsVisible)
        {
            _cancellation.Cancel();
        }

        base.OnClosed(e);
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        Details.IsVisible = Results.SelectedItem is SuggestionRow;
        if (Results.SelectedItem is not SuggestionRow row)
        {
            return;
        }

        var suggestion = row.Suggestion;
        RenderSentence(OriginalSentence, suggestion, suggestion.Original.Length == 0 ? "│" : suggestion.Original);
        RenderSentence(RevisedSentence, suggestion, suggestion.Candidate.Replacement == " " ? "␣" : suggestion.Candidate.Replacement);
        Reason.Text = suggestion.Candidate.Reason;
    }

    private void RenderSentence(TextBlock block, Suggestion suggestion, string marked)
    {
        var dark = ActualThemeVariant == ThemeVariant.Dark;
        block.Inlines =
        [
            new Run(suggestion.Sentence[..suggestion.SentenceOffset]),
            new Run(marked)
            {
                FontWeight = FontWeight.Bold,
                Foreground = new SolidColorBrush(Color.Parse(dark ? "#FFF1C2" : "#302500")),
                Background = new SolidColorBrush(Color.Parse(dark ? "#654C16" : "#FFE49B")),
            },
            new Run(suggestion.Sentence[(suggestion.SentenceOffset + suggestion.Original.Length)..]),
        ];
    }

    private void UpdateSelection()
    {
        var count = _rows.Count(row => row.Checked);
        CheckedCount.Text = _rows.Count == 0 ? string.Empty : $"적용할 제안 {count}개";
        Apply.IsEnabled = count > 0;
    }

    private void OnApply(object? sender, RoutedEventArgs e)
    {
        if (_session is not null)
        {
            PluginApp.Response = _session.Apply(_rows.Where(row => row.Checked).Select(row => row.Suggestion));
            Close();
        }
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}

internal sealed class SuggestionRow(Suggestion suggestion, Action selectionChanged)
{
    private bool _checked;
    internal Suggestion Suggestion { get; } = suggestion;

    public string Cue => $"{Suggestion.Source.ParagraphIndex + 1}번";

    public string Kind => Suggestion.Candidate.Kind switch
    {
        IssueKind.Spelling => "맞춤법",
        IssueKind.Spacing => "띄어쓰기",
        IssueKind.Grammar => "문법",
        _ => throw new InvalidOperationException(),
    };

    public string Summary => Suggestion.Original.Length == 0
        ? $"{Suggestion.Sentence[Suggestion.SentenceOffset - 1]}{Suggestion.Sentence[Suggestion.SentenceOffset]} → " +
          $"{Suggestion.Sentence[Suggestion.SentenceOffset - 1]} {Suggestion.Sentence[Suggestion.SentenceOffset]}"
        : $"{Suggestion.Original} → {Suggestion.Candidate.Replacement}";

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked != value)
            {
                _checked = value;
                selectionChanged();
            }
        }
    }
}
