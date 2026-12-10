using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Threading;

namespace font_displayer;

public class FontItem : INotifyPropertyChanged
{
    public string Name { get; init; } = "";
    public FontFamily Family { get; init; } = new();
    public string AutomaticTags { get; init; } = "";
    public DateTime? FontDateUtc { get; set; }
    public bool HasFontDate => FontDateUtc.HasValue;
    private bool favorite;
    private string tags = "";
    public bool Favorite { get => favorite; set { favorite = value; Changed(nameof(Favorite)); Changed(nameof(Star)); } }
    public string Tags { get => tags; set { tags = value; Changed(nameof(Tags)); Changed(nameof(TagsDisplay)); } }
    public string Star => Favorite ? "★" : "☆";
    public string TagsDisplay => string.Join("   ", new[] { string.IsNullOrWhiteSpace(AutomaticTags) ? "" : "Suggested: " + AutomaticTags, string.IsNullOrWhiteSpace(Tags) ? "" : "Yours: " + Tags }.Where(s => s.Length > 0));
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed(string name) => PropertyChanged?.Invoke(this, new(name));
}
public class FontData { public bool Favorite { get; set; } public string Tags { get; set; } = ""; }
public class SavedData { public string Preview { get; set; } = "The quick brown fox jumps over the lazy dog"; public int Size { get; set; } = 36; public Dictionary<string, FontData> Fonts { get; set; } = new(); }

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private readonly ObservableCollection<FontItem> fonts = new();
    private ICollectionView? view;
    private readonly string dataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FontFinder", "settings.json");
    private SavedData saved = new();
    private readonly DispatcherTimer saveTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private readonly DispatcherTimer filterTimer = new() { Interval = TimeSpan.FromMilliseconds(180) };
    private bool loading = true;
    private bool nameSortClicked, nameDescending, recentSort, recentOldestFirst, datesLoaded, datesLoading;
    private Task? dateLoadingTask;
    private FontItem? selectedFont;
    private SymbolWindow? symbolWindow;
    private const string AlphabetPreview = "ABCDEFGHIJKLMNOPQRSTUVWXYZ\nabcdefghijklmnopqrstuvwxyz\n0123456789 !@#$%^&*()_+-=[]{};:\u0027\",.<>/?\\|`~";
    private string previewText = "The quick brown fox jumps over the lazy dog";
    private static readonly int[] PreviewSizes = { 14, 20, 28, 36, 48, 64, 80 };
    private double previewSize = 36;
    public string PreviewText { get => previewText; set { previewText = value; PropertyChanged?.Invoke(this, new(nameof(PreviewText))); } }
    public double PreviewSize { get => previewSize; set { previewSize = value; PropertyChanged?.Invoke(this, new(nameof(PreviewSize))); } }
    public event PropertyChangedEventHandler? PropertyChanged;

    public MainWindow()
    {
        InitializeComponent(); DataContext = this;
        try { if (File.Exists(dataPath)) saved = JsonSerializer.Deserialize<SavedData>(File.ReadAllText(dataPath)) ?? new(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { MessageBox.Show("Could not read saved settings. The app will start with defaults.\n\n" + ex.Message, "Font Finder", MessageBoxButton.OK, MessageBoxImage.Warning); }
        PreviewBox.Text = saved.Preview ?? "";
        SizeSlider.Value = Array.IndexOf(PreviewSizes, PreviewSizes.MinBy(size => Math.Abs(size - (long)saved.Size)));
        UpdatePreview(); PreviewSize = PreviewSizes[(int)SizeSlider.Value];
        foreach (var family in Fonts.SystemFontFamilies.OrderBy(f => f.Source, StringComparer.CurrentCultureIgnoreCase))
        {
            var item = new FontItem { Name = family.Source, Family = family, AutomaticTags = FontClassifier.Classify(family.Source) };
            if (saved.Fonts.TryGetValue(item.Name, out var data)) { item.Favorite = data.Favorite; item.Tags = data.Tags ?? ""; }
            fonts.Add(item);
        }
        view = CollectionViewSource.GetDefaultView(fonts); view.Filter = MatchFont; FontList.ItemsSource = view;
        saveTimer.Tick += (_, _) => { saveTimer.Stop(); Save(); };
        filterTimer.Tick += (_, _) => { filterTimer.Stop(); RefreshFilter(); };
        loading = false; UpdateSortButtons(); UpdateCount();
    }
    private bool MatchFont(object obj)
    {
        var item = (FontItem)obj;
        if (FavoritesOnly.IsChecked == true && !item.Favorite) return false;
        var query = SearchBox.Text.Trim();
        return query.Length == 0 || FontClassifier.Matches(query, item.Name, item.Tags, item.AutomaticTags);
    }
    private void SortByName(object sender, RoutedEventArgs e)
    {
        if (recentSort || !nameSortClicked) nameDescending = false;
        else nameDescending = !nameDescending;
        nameSortClicked = true;
        recentSort = false;
        ApplySort();
    }
    private async void SortByRecent(object sender, RoutedEventArgs e)
    {
        recentOldestFirst = recentSort && !recentOldestFirst;
        recentSort = true;
        nameSortClicked = false;
        ApplySort();
        if (!datesLoaded)
        {
            dateLoadingTask ??= LoadFontDatesAsync();
            await dateLoadingTask;
        }
    }
    private async Task LoadFontDatesAsync()
    {
        datesLoading = true;
        UpdateSortButtons();
        try
        {
            var dates = await Task.Run(FontDates.ReadInstalledFontDates);
            foreach (var font in fonts)
                font.FontDateUtc = dates.TryGetValue(font.Name, out var date) ? date : null;
            datesLoaded = true;
            if (recentSort) ApplySort();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not read font file dates. Fonts will be sorted by name.\n\n" + ex.Message, "Font Finder", MessageBoxButton.OK, MessageBoxImage.Warning);
            recentSort = false;
            nameDescending = false;
            ApplySort();
        }
        finally
        {
            dateLoadingTask = null;
            datesLoading = false;
            UpdateSortButtons();
        }
    }
    private void ApplySort()
    {
        if (view == null) return;
        using (view.DeferRefresh())
        {
            view.SortDescriptions.Clear();
            if (recentSort && datesLoaded)
            {
                // Missing dates remain at the end in both directions.
                view.SortDescriptions.Add(new SortDescription(nameof(FontItem.HasFontDate), ListSortDirection.Descending));
                view.SortDescriptions.Add(new SortDescription(nameof(FontItem.FontDateUtc), recentOldestFirst ? ListSortDirection.Ascending : ListSortDirection.Descending));
            }
            view.SortDescriptions.Add(new SortDescription(nameof(FontItem.Name), (recentSort ? recentOldestFirst : nameDescending) ? ListSortDirection.Descending : ListSortDirection.Ascending));
        }
        UpdateSortButtons();
    }
    private void UpdateSortButtons()
    {
        if (NameSortButton == null || RecentSortButton == null) return;
        NameSortButton.Content = "Name " + (nameDescending && !recentSort ? "↓" : "↑");
        RecentSortButton.Content = "Recently added " + (recentOldestFirst && recentSort ? "↑" : "↓") + (datesLoading ? " (loading…)" : "");
        NameSortButton.Background = (Brush)new BrushConverter().ConvertFromString(recentSort ? "White" : "#E8E2FA")!;
        RecentSortButton.Background = (Brush)new BrushConverter().ConvertFromString(recentSort ? "#E8E2FA" : "White")!;
    }
    private void RefreshFilter() { view?.Refresh(); UpdateCount(); }
    private void UpdateCount() { if (CountText != null && view != null) CountText.Text = $"{view.Cast<object>().Count()} of {fonts.Count} fonts"; }
    private void ScheduleSave() { if (loading) return; saveTimer.Stop(); saveTimer.Start(); }
    private void Save()
    {
        try
        {
            saved.Preview = PreviewBox.Text; saved.Size = (int)PreviewSize;
            // Preserve entries for fonts that may be temporarily unavailable.
            foreach (var item in fonts) { if (item.Favorite || !string.IsNullOrWhiteSpace(item.Tags)) saved.Fonts[item.Name] = new() { Favorite = item.Favorite, Tags = item.Tags }; else saved.Fonts.Remove(item.Name); }
            Directory.CreateDirectory(Path.GetDirectoryName(dataPath)!);
            File.WriteAllText(dataPath, JsonSerializer.Serialize(saved, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { MessageBox.Show("Could not save your font settings.\n\n" + ex.Message, "Font Finder", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    protected override void OnClosing(CancelEventArgs e) { CommitPendingCategory(); if (saveTimer.IsEnabled) { saveTimer.Stop(); Save(); } base.OnClosing(e); }
    private void OpenSymbolFinder(object sender, RoutedEventArgs e)
    {
        if (symbolWindow != null)
        {
            if (symbolWindow.WindowState == WindowState.Minimized) symbolWindow.WindowState = WindowState.Normal;
            symbolWindow.Activate();
            return;
        }
        var window = new SymbolWindow { Owner = this };
        symbolWindow = window;
        window.Closed += (_, _) => symbolWindow = null;
        window.Show();
    }
    private void PreviewChanged(object sender, TextChangedEventArgs e) { if (PreviewBox == null) return; UpdatePreview(); ScheduleSave(); }
    private void AlphabetModeChanged(object sender, RoutedEventArgs e) { if (PreviewBox != null) UpdatePreview(); }
    private void UpdatePreview() => PreviewText = AlphabetToggle?.IsChecked == true ? AlphabetPreview : string.IsNullOrEmpty(PreviewBox.Text) ? "Aaron is awesome!" : PreviewBox.Text;
    private void PreviewSizeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        int index = Math.Clamp((int)Math.Round(e.NewValue), 0, PreviewSizes.Length - 1);
        PreviewSize = PreviewSizes[index];
        ScheduleSave();
    }
    private void FilterChanged(object sender, RoutedEventArgs e) { if (loading || filterTimer == null) return; filterTimer.Stop(); filterTimer.Start(); }
    private void ToggleFavorite(object sender, RoutedEventArgs e) { if (sender is Button { Tag: FontItem item }) { item.Favorite = !item.Favorite; ScheduleSave(); if (FavoritesOnly.IsChecked == true) RefreshFilter(); e.Handled = true; } }
    private void FontSelected(object sender, SelectionChangedEventArgs e)
    {
        if (TagsBox == null) return;
        CommitPendingCategory();
        selectedFont = FontList.SelectedItem as FontItem;
        SelectedName.Text = selectedFont?.Name ?? "Select a font";
        SuggestedTags.Text = selectedFont == null ? "Select a font to see suggestions." : string.IsNullOrWhiteSpace(selectedFont.AutomaticTags) ? "No suggestion for this font." : selectedFont.AutomaticTags;
        TagsBox.IsEnabled = selectedFont != null;
        TagsBox.Clear();
        RenderCategories();
    }
    private static List<string> Categories(string text) => text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(t => t.Length > 0).ToList();
    private void TagsKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        CommitPendingCategory();
        RenderCategories();
        e.Handled = true;
    }
    private void CommitPendingCategory()
    {
        if (selectedFont == null || TagsBox == null || string.IsNullOrWhiteSpace(TagsBox.Text)) return;
        var labels = Categories(selectedFont.Tags);
        foreach (var label in Categories(TagsBox.Text))
            if (!labels.Contains(label, StringComparer.CurrentCultureIgnoreCase)) labels.Add(label);
        selectedFont.Tags = string.Join(", ", labels);
        TagsBox.Clear();
        ScheduleSave();
    }
    private void RenderCategories()
    {
        CategoryChips.Children.Clear();
        if (selectedFont == null) return;
        foreach (var label in Categories(selectedFont.Tags))
        {
            var chip = new Border { Background = (Brush)new BrushConverter().ConvertFromString("#E8E2FA")!, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(8, 3, 3, 3) };
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(new TextBlock { Text = label, Foreground = (Brush)new BrushConverter().ConvertFromString("#58479F")!, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 150 });
            var remove = new Button { Content = "×", FontSize = 16, Foreground = (Brush)new BrushConverter().ConvertFromString("#58479F")!, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(5, 0, 4, 0), ToolTip = "Remove " + label };
            AutomationProperties.SetName(remove, "Remove category " + label);
            remove.Click += (_, _) => RemoveCategory(label);
            content.Children.Add(remove); chip.Child = content; CategoryChips.Children.Add(chip);
        }
    }
    private void RemoveCategory(string label)
    {
        if (selectedFont == null) return;
        var labels = Categories(selectedFont.Tags);
        labels.RemoveAll(t => string.Equals(t, label, StringComparison.CurrentCultureIgnoreCase));
        selectedFont.Tags = string.Join(", ", labels);
        RenderCategories();
        ScheduleSave();
    }
}
