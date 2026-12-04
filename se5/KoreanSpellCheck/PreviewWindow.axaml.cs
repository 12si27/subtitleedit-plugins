using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using SubtitleEdit.Plugins.Shared;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

public partial class PreviewWindow : Window
{
    private readonly PluginRequest _request;
    private readonly IBrush _beforeHighlight;
    private readonly IBrush _afterHighlight;
    private CancellationTokenSource? _checkCancellation;
    private SpellCheckSession? _session;
    private List<SuggestionRow> _rows = new();
    private bool _closed;

    public PreviewWindow() : this(new PluginRequest()) { }

    internal PreviewWindow(PluginRequest request)
    {
        _request = request;
        InitializeComponent();

        var dark = PluginApp.ResolveThemeVariant(request) == ThemeVariant.Dark;
        var theme = request.ThemeColors;
        var background = ThemeColor(theme?.BackgroundColor, dark ? "#212121" : "#F5F5F5");
        var foreground = ThemeColor(theme?.ForegroundColor, dark ? "#F0F0F0" : "#202020");
        var accent = ThemeColor(theme?.AccentColor, dark ? "#3578C0" : "#2068B5");
        Resources["ReviewSurface"] = new SolidColorBrush(Blend(background, dark ? Colors.Black : Colors.White, 0.4));
        Resources["ReviewHeader"] = new SolidColorBrush(ThemeColor(theme?.BackgroundColorHeader, dark ? "#303030" : "#ECECEC"));
        Resources["ReviewBorder"] = new SolidColorBrush(Blend(background, dark ? Colors.White : Colors.Black, 0.14));
        Resources["ReviewHover"] = new SolidColorBrush(Blend(background, dark ? Colors.White : Colors.Black, 0.08));
        Resources["ReviewSelected"] = new SolidColorBrush(Blend(background, accent, dark ? 0.6 : 0.23));
        Resources["ReviewMuted"] = new SolidColorBrush(Blend(foreground, background, 0.38));
        Resources["ReviewLink"] = new SolidColorBrush(Color.Parse(dark ? "#83B8F4" : "#2869A8"));
        Resources["ReviewChip"] = new SolidColorBrush(Blend(background, accent, dark ? 0.32 : 0.12));
        _beforeHighlight = new SolidColorBrush(Color.Parse(dark ? "#663B3D" : "#FFDEDD"));
        _afterHighlight = new SolidColorBrush(Color.Parse(dark ? "#2D5A43" : "#D6F1DB"));

        Results.ItemTemplate = new FuncDataTemplate<SuggestionRow>((row, _) => row is null ? null : BuildRow(row));
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        this.BringToForeground();
        using var cancellation = new CancellationTokenSource();
        _checkCancellation = cancellation;
        try
        {
            var session = new SpellCheckSession(_request);
            _session = session;
            if (session.SelectedCount == 0)
            {
                Status.Text = "검사할 자막이 없습니다.";
                EmptyTitle.Text = "검사할 자막이 없습니다";
                EmptyDescription.Text = "자막을 선택한 뒤 다시 실행해 주세요.";
                EmptyState.IsVisible = true;
                return;
            }

            var suggestions = await Task.Run(() => session.Check(cancellation.Token));
            if (_closed)
            {
                return;
            }

            var paragraphs = _request.Subtitle.Paragraphs!;
            _rows = suggestions.GroupBy(item => item.Source.ParagraphIndex)
                .Select(group => new SuggestionRow(group.Key, paragraphs[group.Key].Text,
                    group.OrderBy(item => item.Source.Range.Start).ToArray(), UpdateSelection))
                .ToList();
            Status.Text = _rows.Count == 0 ? $"검사한 자막 {session.SelectedCount}개에서 수정 제안을 찾지 못했습니다."
                : $"검사한 자막 {session.SelectedCount}개 · 제안이 있는 자막 {_rows.Count}개";
            Review.IsVisible = _rows.Count > 0;
            EmptyState.IsVisible = _rows.Count == 0;
            Results.ItemsSource = _rows;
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
                Review.IsVisible = false;
                EmptyTitle.Text = "검사 중 문제가 발생했습니다";
                EmptyDescription.Text = exception.Message;
                EmptyState.IsVisible = true;
            }
        }
        finally
        {
            _checkCancellation = null;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        _checkCancellation?.Cancel();
        base.OnClosed(e);
    }

    private Border BuildRow(SuggestionRow row)
    {
        var check = new CheckBox
        {
            MinHeight = 0,
            MinWidth = 0,
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(check, $"{row.Cue}번 자막 수정 적용");
        check.Bind(CheckBox.IsCheckedProperty, new Binding(nameof(SuggestionRow.Checked))
        {
            Source = row,
            Mode = BindingMode.TwoWay,
        });

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("44,64,116,*,*"), MinHeight = 48 };
        grid.Children.Add(check);
        AddCell(new TextBlock
        {
            Text = row.Cue,
            Foreground = (IBrush)Resources["ReviewMuted"]!,
        }, 1);

        var kind = new Border
        {
            Background = (IBrush)Resources["ReviewChip"]!,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = row.Kind,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
            },
        };
        Grid.SetColumn(kind, 2);
        grid.Children.Add(kind);
        AddCell(BuildDiffCell(row.Diff.Before, _beforeHighlight), 3);
        AddCell(BuildDiffCell(row.Diff.After, _afterHighlight), 4);
        return new Border
        {
            BorderBrush = (IBrush)Resources["ReviewBorder"]!,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = grid,
        };

        void AddCell(TextBlock cell, int column)
        {
            cell.Margin = new Thickness(10, 8);
            cell.FontSize = 13;
            cell.VerticalAlignment = column > 2 ? VerticalAlignment.Top : VerticalAlignment.Center;
            Grid.SetColumn(cell, column);
            grid.Children.Add(cell);
        }
    }

    private static TextBlock BuildDiffCell(IReadOnlyList<DiffPart> parts, IBrush highlight)
    {
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap };
        foreach (var part in parts)
        {
            text.Inlines!.Add(new Run(part.Text) { Background = part.Changed ? highlight : null });
        }

        return text;
    }

    private static Color ThemeColor(string? value, string fallback) =>
        Color.TryParse(value, out var color) && color.A > 0 ? color : Color.Parse(fallback);

    private static Color Blend(Color from, Color to, double amount) => Color.FromRgb(
        (byte)Math.Round(from.R + (to.R - from.R) * amount),
        (byte)Math.Round(from.G + (to.G - from.G) * amount),
        (byte)Math.Round(from.B + (to.B - from.B) * amount));

    private void UpdateSelection()
    {
        var count = _rows.Count(row => row.Checked);
        CheckedCount.Text = _rows.Count == 0 ? string.Empty : $"적용할 자막 {count}개";
        Apply.IsEnabled = count > 0;
        SelectAll.IsEnabled = _rows.Count > 0;
        SelectAll.IsChecked = count == 0 ? false : count == _rows.Count ? true : null;
    }

    private void OnSelectAll(object? sender, RoutedEventArgs e)
    {
        var isChecked = _rows.Any(row => !row.Checked);
        foreach (var row in _rows)
        {
            row.Checked = isChecked;
        }
    }

    private void OnApply(object? sender, RoutedEventArgs e)
    {
        if (_session is not null)
        {
            PluginApp.Response = _session.Apply(_rows.Where(row => row.Checked).SelectMany(row => row.Suggestions));
            Close();
        }
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}

internal sealed class SuggestionRow(int cueIndex, string original, Suggestion[] suggestions, Action selectionChanged)
    : ObservableObject
{
    private bool _checked;

    internal IReadOnlyList<Suggestion> Suggestions { get; } = suggestions;
    internal CueDiff Diff { get; } = CueDiff.Create(original, suggestions);
    internal string Cue => (cueIndex + 1).ToString();

    internal string Kind => suggestions.Select(item => item.Candidate.Kind).Distinct().Count() > 1
        ? "맞춤법, 띄어쓰기"
        : suggestions[0].Candidate.Kind == IssueKind.Spelling ? "맞춤법" : "띄어쓰기";

    public bool Checked
    {
        get => _checked;
        set
        {
            if (SetProperty(ref _checked, value))
            {
                selectionChanged();
            }
        }
    }
}
