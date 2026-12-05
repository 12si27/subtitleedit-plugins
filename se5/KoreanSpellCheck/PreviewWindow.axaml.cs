using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using Projektanker.Icons.Avalonia;
using System.Text.RegularExpressions;
using SubtitleEdit.Plugins.Shared;

namespace SubtitleEdit.Plugins.KoreanSpellCheck;

public partial class PreviewWindow : Window
{
    private readonly PluginRequest _request;
    private readonly UiStrings _strings;
    private readonly IBrush _beforeHighlight;
    private readonly IBrush _afterHighlight;
    private CancellationTokenSource? _checkCancellation;
    private SpellCheckSession? _session;
    private List<SuggestionRow> _rows = new();
    private List<SuggestionRow>? _allRows;
    private List<SuggestionRow>? _unambiguousRows;
    private readonly CheckPreferences _preferences;
    private bool _closed;
    private WindowPlacement? _normalPlacement;
    private string _sortColumn = "number";
    private bool _sortDescending;
    private string _filter = "all";
    private bool _spacingFirst;

    public PreviewWindow() : this(new PluginRequest()) { }

    internal PreviewWindow(PluginRequest request)
    {
        _request = request;
        _strings = UiStrings.For(request.UiLanguage);
        InitializeComponent();
        _preferences = CheckPreferences.Load();
        ExcludeAmbiguous.Content = _strings.ExcludeAmbiguous;
        ExcludeAmbiguous.IsChecked = _preferences.ExcludeAmbiguous;
        var placement = WindowPlacement.Load()?.Fit(Screens.All);
        if (placement is not null)
        {
            MinWidth = Math.Min(MinWidth, placement.Width);
            MinHeight = Math.Min(MinHeight, placement.Height);
            Width = placement.Width;
            Height = placement.Height;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(placement.X, placement.Y);
        }

        Title = _strings.Title;
        Status.Text = _strings.LoadingModel;
        LoadingText.Text = _strings.LoadingModel;
        LanguagePromptTitle.Text = _strings.LanguageWarningTitle;
        LanguagePromptMessage.Text = _strings.LanguageWarningMessage;
        LanguageCancelButton.Content = _strings.Cancel;
        LanguageContinueButton.Content = _strings.Continue;
        CreditPluginBy.Text = _strings.CreditPluginBy;
        KiwiCreditText.Text = $") · Kiwi {Kiwi.Version} (";
        KiwiLicenseLink.NavigateUri = new Uri($"https://github.com/bab2min/Kiwi/blob/v{Kiwi.Version}/LICENSE");
        UpdateSortHeadings();
        EditHint.Text = _strings.EditHint;
        DownloadTitle.Text = _strings.DownloadTitle;
        DownloadButton.Content = _strings.Download;
        PromptTitle.Text = _strings.DownloadTitle;
        PromptQuestion.Text = _strings.DownloadQuestion;
        PromptLaterButton.Content = _strings.NotNow;
        PromptDownloadButton.Content = _strings.Download;
        CancelButton.Content = _strings.Cancel;
        Apply.Content = _strings.ApplySelected;
        EmptyTitle.Text = _strings.NoSuggestionsTitle;
        EmptyDescription.Text = _strings.NoSuggestionsDescription;
        AutomationProperties.SetName(SelectAll, _strings.SelectAll);
        AutomationProperties.SetName(Results, _strings.Suggestions);

        var dark = PluginApp.ResolveThemeVariant(request) == ThemeVariant.Dark;
        var theme = request.ThemeColors;
        var background = ThemeColor(theme?.BackgroundColor, dark ? "#212121" : "#FFFFFF");
        var accent = ThemeColor(theme?.AccentColor, "#4C6EF5");
        var lightness = (background.R + background.G + background.B) / 3;
        Background = new SolidColorBrush(dark ? background : Shift(background, -12));
        Resources["ReviewSurface"] = new SolidColorBrush(dark ? Shift(background, -3) : background);
        Resources["ReviewHeader"] = new SolidColorBrush(ThemeColor(theme?.BackgroundColorHeader, dark ? "#303030" : "#ECECEC"));
        Resources["ReviewBorder"] = new SolidColorBrush(Shift(background, dark ? 17 : -33));
        Resources["ReviewFieldBorder"] = new SolidColorBrush(Shift(background, dark ? 24 : -51));
        Resources["ReviewButtonBar"] = new SolidColorBrush(Shift(background, dark ? 2 : -17));
        Resources["ReviewButton"] = new SolidColorBrush(Shift(background, dark ? 12 : -5));
        Resources["ReviewHover"] = new SolidColorBrush(Shift(background, dark ? 21 : -29));
        Resources["ReviewAccent"] = new SolidColorBrush(accent);
        Resources["ReviewAccentSoft"] = new SolidColorBrush(Color.FromArgb((byte)(dark ? 70 : 46), accent.R, accent.G, accent.B));
        Resources["ReviewAccentHover"] = new SolidColorBrush(Shift(accent, 14));
        Resources["ReviewOnAccent"] = new SolidColorBrush(ContrastOnAccent(accent));
        Resources["ReviewSelected"] = new SolidColorBrush(Blend(background, accent, dark ? 0.6 : 0.23));
        Resources["ReviewMuted"] = new SolidColorBrush(Gray(lightness + (dark ? 122 : -157)));
        Resources["ReviewLink"] = new SolidColorBrush(Color.Parse(dark ? "#83B8F4" : "#2869A8"));
        Resources["SpellingChipForeground"] = new SolidColorBrush(Color.Parse(dark ? "#E8B04C" : "#8A5A00"));
        Resources["SpacingChipForeground"] = new SolidColorBrush(Color.Parse(dark ? "#5FC6D8" : "#006B7D"));
        Resources["SpellingChipBackground"] = new SolidColorBrush(Color.FromArgb(0x20, 0xE8, 0xB0, 0x4C));
        Resources["SpacingChipBackground"] = new SolidColorBrush(Color.FromArgb(0x20, 0x5F, 0xC6, 0xD8));
        _beforeHighlight = new SolidColorBrush(Color.Parse(dark ? "#663B3D" : "#FFDEDD"));
        _afterHighlight = new SolidColorBrush(Color.Parse(dark ? "#2D5A43" : "#D6F1DB"));

        Results.ItemTemplate = new FuncDataTemplate<SuggestionRow>((row, _) => row is null ? null : BuildRow(row));
        Results.SelectionChanged += (_, _) => UpdateReasons();
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        RememberNormalPlacement();
        PositionChanged += (_, _) => RememberNormalPlacement();
        SizeChanged += (_, _) => RememberNormalPlacement();
        this.BringToForeground();
        try
        {
            _session = new SpellCheckSession(_request, _strings);
            if (_session.SelectedCount == 0)
            {
                Status.Text = _strings.NoSubtitlesStatus;
                EmptyTitle.Text = _strings.NoSubtitlesTitle;
                EmptyDescription.Text = _strings.NoSubtitlesDescription;
                EmptyState.IsVisible = true;
                return;
            }

            if (_session.HasNonKoreanTextOnly())
            {
                MainContent.IsEnabled = false;
                CancelButton.IsCancel = false;
                LanguagePrompt.IsVisible = true;
                LanguageCancelButton.IsCancel = true;
                LanguageContinueButton.IsDefault = true;
                LanguageContinueButton.Focus();
                return;
            }

            await PrepareCheckAsync();
        }
        catch (Exception exception)
        {
            if (!_closed)
            {
                ShowCheckError(exception);
            }
        }
    }

    private async void OnContinueLanguage(object? sender, RoutedEventArgs e)
    {
        LanguageContinueButton.IsDefault = false;
        LanguageCancelButton.IsCancel = false;
        LanguagePrompt.IsVisible = false;
        MainContent.IsEnabled = true;
        CancelButton.IsCancel = true;
        try
        {
            await PrepareCheckAsync();
        }
        catch (Exception exception)
        {
            if (!_closed)
            {
                ShowCheckError(exception);
            }
        }
    }

    private async Task PrepareCheckAsync()
    {
        var package = KiwiAssets.CurrentPackage ?? throw new NotSupportedException(_strings.UnsupportedPlatform);
        if (!KiwiAssets.HasLocalAssets(package))
        {
            ShowDownloadState(package);
            ShowDownloadPrompt();

            return;
        }

        await RunCheckAsync(null);
    }

    private void ShowDownloadState(KiwiPackage package)
    {
        Review.IsVisible = false;
        EmptyState.IsVisible = false;
        EditHint.IsVisible = false;
        DownloadState.IsVisible = true;
        DownloadButton.IsEnabled = true;
        DownloadProgress.IsVisible = false;
        DownloadProgressText.IsVisible = false;
        UpdateDownloadProgress(new KiwiDownloadProgress(0, package.Size + KiwiAssets.ModelArchiveSize, false));
        Status.Text = _strings.DownloadRequired;
        DownloadInfo.Text = _strings.Format(_strings.DownloadSizeFormat, Kiwi.Version,
            (package.Size + KiwiAssets.ModelArchiveSize) / 1_000_000.0);
        DownloadDetail.Text = string.Empty;
        DownloadDetail.IsVisible = false;
    }

    // Keep the confirmation in the plugin window. A native owned modal opened
    // during OnOpened can leave the window inaccessible on Linux compositors.
    private void ShowDownloadPrompt()
    {
        PromptDetail.Text = DownloadInfo.Text;
        CancelButton.IsCancel = false;
        MainContent.IsEnabled = false;
        DownloadPrompt.IsVisible = true;
        PromptLaterButton.IsCancel = true;
        PromptDownloadButton.IsDefault = true;
        PromptDownloadButton.Focus();
    }

    private void DismissDownloadPrompt()
    {
        PromptLaterButton.IsCancel = false;
        PromptDownloadButton.IsDefault = false;
        DownloadPrompt.IsVisible = false;
        MainContent.IsEnabled = true;
        CancelButton.IsCancel = true;
    }

    private void OnDeclineDownload(object? sender, RoutedEventArgs e)
    {
        DismissDownloadPrompt();
        DownloadButton.Focus();
    }

    private async void OnDownload(object? sender, RoutedEventArgs e)
    {
        DismissDownloadPrompt();
        if (KiwiAssets.CurrentPackage is { } package)
        {
            await RunCheckAsync(package);
        }
    }

    private void UpdateDownloadProgress(KiwiDownloadProgress state)
    {
        DownloadProgress.IsIndeterminate = state.Installing;
        DownloadProgress.Value = state.Percent;
        DownloadProgressText.Text = _strings.Format(_strings.DownloadProgressFormat,
            state.Downloaded / 1_000_000.0, state.Total / 1_000_000.0, state.Percent);
    }

    private async Task RunCheckAsync(KiwiPackage? downloadPackage)
    {
        if (_closed || _checkCancellation is not null || _session is not { } session)
        {
            return;
        }

        using var cancellation = new CancellationTokenSource();
        _checkCancellation = cancellation;
        var downloading = downloadPackage is not null;
        try
        {
            if (downloadPackage is { } package)
            {
                DownloadButton.IsEnabled = false;
                DownloadDetail.Text = _strings.DownloadingKiwi;
                DownloadDetail.IsVisible = true;
                DownloadProgress.IsVisible = true;
                DownloadProgressText.IsVisible = true;
                UpdateDownloadProgress(new KiwiDownloadProgress(0, package.Size + KiwiAssets.ModelArchiveSize, false));
                Status.Text = _strings.DownloadingKiwi;
                var progress = new Progress<KiwiDownloadProgress>(state =>
                {
                    if (_closed || _checkCancellation != cancellation || !DownloadState.IsVisible)
                    {
                        return;
                    }

                    UpdateDownloadProgress(state);
                    Status.Text = state.Installing ? _strings.InstallingKiwi : _strings.DownloadingKiwi;
                    DownloadDetail.Text = Status.Text;
                });

                await Task.Run(() => KiwiInstaller.InstallAsync(package, KiwiAssets.DefaultDirectory,
                    _strings, progress, cancellation.Token), cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
                downloading = false;
            }

            if (_closed)
            {
                return;
            }

            DownloadState.IsVisible = false;
            Status.Text = _strings.LoadingModel;
            LoadingState.IsVisible = true;
            EditHint.IsVisible = true;
            var suggestions = await Task.Run(() => session.Check(cancellation.Token, excludeAmbiguous: false), cancellation.Token);
            if (_closed)
            {
                return;
            }

            var paragraphs = _request.Subtitle.Paragraphs!;
            _allRows = suggestions.GroupBy(item => item.Source.ParagraphIndex)
                .Select(group => new SuggestionRow(group.Key, paragraphs[group.Key].Text,
                    group.OrderBy(item => item.Source.Range.Start).ToArray(), _request.Subtitle.Format,
                    _strings, UpdateSelection))
                .ToList();
            _unambiguousRows = _allRows.Select(row =>
                {
                    var safe = row.Suggestions.Where(item => !item.Ambiguous).ToArray();
                    return safe.Length == row.Suggestions.Count ? row : safe.Length == 0 ? null :
                        new SuggestionRow(row.ParagraphIndex, paragraphs[row.ParagraphIndex].Text, safe,
                            _request.Subtitle.Format, _strings, UpdateSelection);
                }).OfType<SuggestionRow>().ToList();
            LoadingState.IsVisible = false;
            ExcludeAmbiguous.IsEnabled = true;
            StatusBar.IsVisible = false;
            ResultsToolbar.IsVisible = true;
            ShowSuggestions();
        }
        catch (OperationCanceledException) when (_closed)
        {
        }
        catch (Exception exception)
        {
            if (!_closed)
            {
                if (downloading && downloadPackage is { } package)
                {
                    ShowDownloadState(package);
                    Status.Text = _strings.DownloadFailed;
                    DownloadDetail.Text = exception.Message;
                    DownloadDetail.IsVisible = true;
                }
                else
                {
                    ShowCheckError(exception);
                }
            }
        }
        finally
        {
            _checkCancellation = null;
        }
    }

    private void OnExcludeAmbiguous(object? sender, RoutedEventArgs e)
    {
        _preferences.ExcludeAmbiguous = ExcludeAmbiguous.IsChecked == true;
        _preferences.Save();
        ShowSuggestions();
    }

    private void ShowSuggestions()
    {
        if (_allRows is null || _unambiguousRows is null || _session is null) return;
        _rows = _preferences.ExcludeAmbiguous ? _unambiguousRows : _allRows;
        _spacingFirst = SuggestionRow.SpacingFirst(_rows);
        Status.Text = _rows.Count == 0
            ? _strings.Format(_strings.NoSuggestionsSummaryFormat, _session.SelectedCount)
            : string.Empty;
        ResultsSummary.Text = _strings.Format(_strings.ResultsSummaryFormat, _session.SelectedCount, _rows.Count);
        Review.IsVisible = _rows.Count > 0;
        EditHint.IsVisible = Review.IsVisible;
        EmptyState.IsVisible = _rows.Count == 0;
        UpdateFilterButtons();
        RefreshResults();
        UpdateSelection();
    }

    private void ShowCheckError(Exception exception)
    {
        Status.Text = exception.Message;
        StatusBar.IsVisible = true;
        ResultsToolbar.IsVisible = false;
        DownloadState.IsVisible = false;
        LoadingState.IsVisible = false;
        Review.IsVisible = false;
        EditHint.IsVisible = false;
        EmptyTitle.Text = _strings.ErrorTitle;
        EmptyDescription.Text = exception.Message;
        EmptyState.IsVisible = true;
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        _checkCancellation?.Cancel();
        _normalPlacement?.Save();
        base.OnClosed(e);
    }

    private void RememberNormalPlacement()
    {
        if (WindowState == WindowState.Normal && ClientSize.Width > 0 && ClientSize.Height > 0)
        {
            _normalPlacement = new WindowPlacement(Position.X, Position.Y, ClientSize.Width, ClientSize.Height);
        }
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
        AutomationProperties.SetName(check, _strings.Format(_strings.ApplyRowAutomationFormat, row.Cue));
        check.Bind(CheckBox.IsCheckedProperty, new Binding(nameof(SuggestionRow.Checked))
        {
            Source = row,
            Mode = BindingMode.TwoWay,
        });

        var grid = new Grid { MinHeight = 48 };
        foreach (var headerColumn in HeaderGrid.ColumnDefinitions)
        {
            var column = new ColumnDefinition();
            column.Bind(ColumnDefinition.WidthProperty, new Binding(nameof(ColumnDefinition.Width)) { Source = headerColumn });
            grid.ColumnDefinitions.Add(column);
        }
        grid.Children.Add(check);
        AddCell(new TextBlock
        {
            Text = row.Cue,
            Foreground = (IBrush)Resources["ReviewMuted"]!,
        }, 1);

        var kind = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 4, 0, 4) };
        foreach (var category in _spacingFirst ? new[] { IssueKind.Spacing, IssueKind.Spelling } : new[] { IssueKind.Spelling, IssueKind.Spacing })
        {
            if (row.Suggestions.Any(item => item.Candidate.Kind == category))
                kind.Children.Add(category == IssueKind.Spelling
                    ? MakeKindChip(_strings.SpellingKind, "mdi-spellcheck", "Spelling")
                    : MakeKindChip(_strings.SpacingKind, "mdi-keyboard-space", "Spacing"));
        }
        Grid.SetColumn(kind, 2);
        grid.Children.Add(kind);
        var beforePreview = BuildDiffCell(row.CurrentDiff.Before, _beforeHighlight);
        AddCell(beforePreview, 3);
        var afterPreview = BuildDiffCell(row.CurrentDiff.After, _afterHighlight);
        AddCell(afterPreview, 4);
        var afterEditArea = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            IsVisible = false,
        };
        var afterEditor = new TextBox
        {
            Text = row.EditorText,
            AcceptsReturn = false,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 48,
            Margin = new Thickness(10, 6, 4, 6),
            Padding = new Thickness(6, 4),
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Top,
            Background = (IBrush)Resources["ReviewSurface"]!,
            BorderBrush = (IBrush)Resources["ReviewBorder"]!,
            BorderThickness = new Thickness(1),
        };
        var commitEdit = new Button
        {
            Content = "✓",
            Width = 30,
            Height = 30,
            MinWidth = 30,
            MinHeight = 30,
            Margin = new Thickness(0, 6, 10, 6),
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(4),
            Background = (IBrush)Resources["ReviewHeader"]!,
            BorderBrush = (IBrush)Resources["ReviewBorder"]!,
            BorderThickness = new Thickness(1),
            Foreground = (IBrush)Resources["ReviewLink"]!,
            VerticalAlignment = VerticalAlignment.Top,
        };
        AutomationProperties.SetName(afterEditor, _strings.Format(_strings.EditRowAutomationFormat, row.Cue));
        AutomationProperties.SetName(commitEdit, _strings.Format(_strings.CommitRowAutomationFormat, row.Cue));
        afterEditor.TextChanged += (_, _) => row.SetEditedText(afterEditor.Text ?? string.Empty);
        afterPreview.DoubleTapped += (_, _) =>
        {
            afterPreview.IsVisible = false;
            afterEditArea.IsVisible = true;
            afterEditor.Focus();
            afterEditor.CaretIndex = afterEditor.Text?.Length ?? 0;
        };
        afterEditor.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Enter)
            {
                args.Handled = true;
                if ((args.KeyModifiers & KeyModifiers.Shift) == 0)
                {
                    CommitEdit();
                }
                else
                {
                    var selectionStart = afterEditor.SelectionStart;
                    var selectionLength = afterEditor.SelectionEnd - selectionStart;
                    afterEditor.Text = (afterEditor.Text ?? string.Empty)
                        .Remove(selectionStart, selectionLength)
                        .Insert(selectionStart, "\n");
                    afterEditor.CaretIndex = selectionStart + 1;
                }
            }
        };
        commitEdit.Click += (_, _) => CommitEdit();
        afterEditArea.Children.Add(afterEditor);
        Grid.SetColumn(commitEdit, 1);
        afterEditArea.Children.Add(commitEdit);
        Grid.SetColumn(afterEditArea, 4);
        grid.Children.Add(afterEditArea);

        void CommitEdit()
        {
            row.SetEditedText(afterEditor.Text ?? string.Empty);
            var diff = row.CurrentDiff;
            SetDiffCell(beforePreview, diff.Before, _beforeHighlight);
            SetDiffCell(afterPreview, diff.After, _afterHighlight);
            afterEditArea.IsVisible = false;
            afterPreview.IsVisible = true;
            if (ReferenceEquals(Results.SelectedItem, row))
                UpdateReasons();
        }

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

    private void UpdateReasons()
    {
        ReasonContent.Children.Clear();
        if (Results.SelectedItem is not SuggestionRow row)
        {
            ReasonPanel.IsVisible = false;
            return;
        }

        ReasonPanel.IsVisible = true;
        var heading = _strings.ReasonHeading + (row.EditedText is null ? string.Empty : $" · {_strings.OriginalSuggestionsNote}");
        ReasonContent.Children.Add(new TextBlock { Text = heading, FontWeight = FontWeight.SemiBold, FontSize = 12 });
        foreach (var suggestion in row.Suggestions)
        {
            var candidate = suggestion.Candidate;
            var label = candidate.Kind == IssueKind.Spelling
                ? $"{suggestion.Original} → {candidate.Replacement}"
                : candidate.Context ?? _strings.SpacingKind;
            ReasonContent.Children.Add(new TextBlock
            {
                Text = $"{label}  ·  {_strings.Reason(candidate.Reason)}",
                Foreground = (IBrush)Resources["ReviewMuted"]!,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
            });
        }
    }

    private Border MakeKindChip(string label, string icon, string palette)
    {
        var foreground = (IBrush)Resources[palette + "ChipForeground"]!;
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
        content.Children.Add(new Icon { Value = icon, FontSize = 13, Foreground = foreground, VerticalAlignment = VerticalAlignment.Center });
        content.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = foreground, VerticalAlignment = VerticalAlignment.Center });
        return new Border
        {
            Background = (IBrush)Resources[palette + "ChipBackground"]!,
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(7, 2),
            Margin = new Thickness(0, 2, 5, 2),
            Child = content,
        };
    }

    private static TextBlock BuildDiffCell(IReadOnlyList<DiffPart> parts, IBrush highlight)
    {
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap };
        SetDiffCell(text, parts, highlight);
        return text;
    }

    private static void SetDiffCell(TextBlock text, IReadOnlyList<DiffPart> parts, IBrush highlight)
    {
        text.Inlines!.Clear();
        foreach (var part in parts)
        {
            text.Inlines!.Add(new Run(part.Text) { Background = part.Changed ? highlight : null });
        }
    }

    private static Color ThemeColor(string? value, string fallback) =>
        Color.TryParse(value, out var color) && color.A > 0 ? color : Color.Parse(fallback);

    // Same per-channel surface offsets as Subtitle Edit's EditorChrome palette.
    private static Color Shift(Color color, int amount) => Color.FromRgb(
        (byte)Math.Clamp(color.R + amount, 0, 255),
        (byte)Math.Clamp(color.G + amount, 0, 255),
        (byte)Math.Clamp(color.B + amount, 0, 255));

    private static Color Gray(int value)
    {
        var channel = (byte)Math.Clamp(value, 0, 255);
        return Color.FromRgb(channel, channel, channel);
    }

    private static Color ContrastOnAccent(Color color)
    {
        static double Linear(byte value)
        {
            var channel = value / 255.0;
            return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }

        var luminance = 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
        return 1.05 / (luminance + 0.05) >= 3 ? Colors.White : Colors.Black;
    }

    private static Color Blend(Color from, Color to, double amount) => Color.FromRgb(
        (byte)Math.Round(from.R + (to.R - from.R) * amount),
        (byte)Math.Round(from.G + (to.G - from.G) * amount),
        (byte)Math.Round(from.B + (to.B - from.B) * amount));

    private void UpdateSelection()
    {
        var count = _rows.Count(row => row.Checked);
        CheckedCount.Text = _rows.Count == 0 ? string.Empty : _strings.Format(_strings.ApplyCountFormat, count);
        Apply.IsEnabled = count > 0;
        SelectAll.IsEnabled = _rows.Count > 0;
        SelectAll.IsChecked = count == 0 ? false : count == _rows.Count ? true : null;
    }

    private void OnSortColumn(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string column })
            return;

        _sortDescending = _sortColumn == column && !_sortDescending;
        _sortColumn = column;
        RefreshResults();
        UpdateSortHeadings();
    }

    private void OnFilter(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string filter } || _filter == filter)
            return;

        _filter = filter;
        UpdateFilterButtons();
        RefreshResults();
    }

    private void RefreshResults() => Results.ItemsSource = SuggestionRow.Sort(
        _rows.Where(row => row.MatchesFilter(_filter)), _sortColumn, _sortDescending);

    private void UpdateFilterButtons()
    {
        var first = _spacingFirst ? FilterSpacing : FilterSpelling;
        if (FilterBar.Children[1] != first)
        {
            FilterBar.Children.Remove(first);
            FilterBar.Children.Insert(1, first);
        }
        SetFilterButton(FilterAll, "all", _strings.FilterAll, null, null, _rows.Count);
        SetFilterButton(FilterSpelling, "spelling", _strings.SpellingKind, "mdi-spellcheck", "Spelling", _rows.Count(row => row.MatchesFilter("spelling")));
        SetFilterButton(FilterSpacing, "spacing", _strings.SpacingKind, "mdi-keyboard-space", "Spacing", _rows.Count(row => row.MatchesFilter("spacing")));
    }

    private void SetFilterButton(Button button, string filter, string label, string? icon, string? palette, int count)
    {
        button.Classes.Set("active", _filter == filter);
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
        if (icon is not null && palette is not null)
        {
            content.Children.Add(new Icon
            {
                Value = icon, FontSize = 13, Foreground = (IBrush)Resources[palette + "ChipForeground"]!,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        content.Children.Add(new TextBlock { Text = $"{label} {count}", VerticalAlignment = VerticalAlignment.Center });
        button.Content = content;
        AutomationProperties.SetName(button, $"{label} {count}");
    }

    private void UpdateSortHeadings()
    {
        string Label(string name, string column) => name + (_sortColumn == column ? (_sortDescending ? " ▼" : " ▲") : "");
        ColumnNumber.Content = Label("#", "number");
        ColumnKind.Content = Label(_strings.ColumnKind, "kind");
        ColumnOriginal.Content = Label(_strings.ColumnOriginal, "original");
        ColumnSuggestion.Content = Label(_strings.ColumnSuggestion, "suggestion");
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
            var selectedRows = _rows.Where(row => row.Checked).ToList();
            var editedParagraphs = selectedRows.Where(row => row.EditedText is not null)
                .ToDictionary(row => row.ParagraphIndex, row => row.EditedText!);
            PluginApp.Response = _session.Apply(
                selectedRows.SelectMany(row => row.Suggestions),
                editedParagraphs);
            Close();
        }
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}

internal sealed class SuggestionRow(
    int cueIndex,
    string original,
    Suggestion[] suggestions,
    string subtitleFormat,
    UiStrings strings,
    Action selectionChanged)
    : ObservableObject
{
    private static readonly Regex SubtitleLineBreakPattern = new(
        @"\r\n|[\r\n]|\\[Nn]|<br\s*/?\s*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private readonly string _lineBreakToken = GetLineBreakToken(original, subtitleFormat);
    private bool _checked = true;

    internal IReadOnlyList<Suggestion> Suggestions { get; } = suggestions;
    internal CueDiff Diff { get; } = CueDiff.Create(original, suggestions);
    internal CueDiff CurrentDiff => EditedText is null || EditedText == SuggestedText ? Diff : CueDiff.Compare(original, EditedText);
    internal string Cue => (cueIndex + 1).ToString();
    internal int ParagraphIndex => cueIndex;
    internal string OriginalText => original;
    internal string SuggestedText { get; } = ApplySuggestions(original, suggestions, strings);
    internal string EditorText => SubtitleLineBreakPattern.Replace(EditedText ?? SuggestedText, "\n");
    internal string? EditedText { get; private set; }

    internal string Kind => suggestions.Select(item => item.Candidate.Kind).Distinct().Count() > 1
        ? strings.BothKinds
        : suggestions[0].Candidate.Kind == IssueKind.Spelling ? strings.SpellingKind : strings.SpacingKind;

    internal bool MatchesFilter(string filter) => filter switch
    {
        "spelling" => suggestions.Any(item => item.Candidate.Kind == IssueKind.Spelling),
        "spacing" => suggestions.Any(item => item.Candidate.Kind == IssueKind.Spacing),
        _ => true,
    };

    internal static bool SpacingFirst(IReadOnlyCollection<SuggestionRow> rows) =>
        rows.Count(row => row.MatchesFilter("spacing")) > rows.Count(row => row.MatchesFilter("spelling"));

    internal static List<SuggestionRow> Sort(IEnumerable<SuggestionRow> rows, string column, bool descending)
    {
        var comparer = StringComparer.CurrentCultureIgnoreCase;
        return column switch
        {
            "kind" => (descending ? rows.OrderByDescending(row => row.Kind, comparer) : rows.OrderBy(row => row.Kind, comparer)).ThenBy(row => row.ParagraphIndex).ToList(),
            "original" => (descending ? rows.OrderByDescending(row => row.OriginalText, comparer) : rows.OrderBy(row => row.OriginalText, comparer)).ThenBy(row => row.ParagraphIndex).ToList(),
            "suggestion" => (descending ? rows.OrderByDescending(row => row.EditedText ?? row.SuggestedText, comparer) : rows.OrderBy(row => row.EditedText ?? row.SuggestedText, comparer)).ThenBy(row => row.ParagraphIndex).ToList(),
            _ => (descending ? rows.OrderByDescending(row => row.ParagraphIndex) : rows.OrderBy(row => row.ParagraphIndex)).ToList(),
        };
    }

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

    internal void SetEditedText(string editorText)
    {
        var normalized = editorText.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        EditedText = normalized == SubtitleLineBreakPattern.Replace(SuggestedText, "\n")
            ? null : normalized.Replace("\n", _lineBreakToken, StringComparison.Ordinal);
    }

    private static string ApplySuggestions(string original, IReadOnlyList<Suggestion> suggestions, UiStrings strings)
    {
        foreach (var suggestion in suggestions.OrderByDescending(item => item.Source.Range.Start))
        {
            var range = suggestion.Source.Range;
            if (range.Start < 0 || range.Length < 0 || range.End > original.Length)
            {
                throw new InvalidDataException(strings.InvalidSuggestionRange);
            }

            original = original.Remove(range.Start, range.Length).Insert(range.Start, suggestion.Candidate.Replacement);
        }

        return original;
    }

    private static string GetLineBreakToken(string original, string subtitleFormat)
    {
        var match = SubtitleLineBreakPattern.Match(original);
        if (match.Success)
        {
            return match.Value;
        }

        return subtitleFormat.Contains("Sub Station Alpha", StringComparison.OrdinalIgnoreCase)
            ? @"\N"
            : Environment.NewLine;
    }
}
