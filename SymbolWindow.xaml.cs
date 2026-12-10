using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using System.ComponentModel;

namespace font_displayer;

public sealed class SymbolEntry
{
    public string FontName { get; init; } = "";
    public FontFamily FontFamily { get; init; } = new();
    public string Description { get; init; } = "";
    public string Character { get; init; } = "";
    public string UnicodeCharacter { get; init; } = "";
    public string Detail { get; init; } = "";
    public string SearchText { get; init; } = "";
}
public partial class SymbolWindow : Window
{
    private readonly ObservableCollection<SymbolEntry> symbols = new();
    private ICollectionView? view;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(160) };
    private bool ready;
    public SymbolWindow() : this(Fonts.SystemFontFamilies) { }

    internal SymbolWindow(IEnumerable<FontFamily> families)
    {
        InitializeComponent();
        // WPF can return multiple family objects with the same source name.
        // Keep one representative per name rather than failing on duplicates.
        var installed = new Dictionary<string, FontFamily>(StringComparer.OrdinalIgnoreCase);
        foreach (var family in families) installed.TryAdd(family.Source, family);
        string[] names = { "Webdings", "Wingdings", "Wingdings 2", "Wingdings 3" };
        using (var reader = Resource("SymbolMappings.tsv"))
        {
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                var parts = line.Split('\t');
                var name = names[int.Parse(parts[0])];
                if (!installed.TryGetValue(name, out var family)) continue;
                int position = int.Parse(parts[1]), unicode = int.Parse(parts[2]);
                string code = $"U+{0xF000 + position:X4}";
                string detail = $"{name}  ·  {code}  ·  position {position} (0x{position:X2})  ·  Unicode U+{unicode:X4}";
                symbols.Add(new SymbolEntry { FontName = name, FontFamily = family, Character = char.ConvertFromUtf32(0xF000 + position), UnicodeCharacter = char.ConvertFromUtf32(unicode), Description = parts[3], Detail = detail, SearchText = parts[3] + " " + detail });
            }
        }
        // Segoe UI Symbol supplies a useful standard Unicode complement to the legacy symbol fonts.
        if (installed.TryGetValue("Segoe UI Symbol", out var standard) && new Typeface(standard, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal).TryGetGlyphTypeface(out var glyph))
        {
            using var reader = Resource("UnicodeSymbols.tsv");
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                var parts = line.Split('\t'); int cp = int.Parse(parts[0]);
                if (!glyph.CharacterToGlyphMap.ContainsKey(cp)) continue;
                string character = char.ConvertFromUtf32(cp), detail = $"Segoe UI Symbol  ·  U+{cp:X4}";
                symbols.Add(new SymbolEntry { FontName = "Segoe UI Symbol", FontFamily = standard, Character = character, UnicodeCharacter = character, Description = parts[1], Detail = detail, SearchText = parts[1] + " " + detail });
            }
        }
        FontFilter.Items.Add("All supported fonts");
        foreach (var name in symbols.Select(s => s.FontName).Distinct().OrderBy(s => s)) FontFilter.Items.Add(name);
        FontFilter.SelectedIndex = 0;
        view = CollectionViewSource.GetDefaultView(symbols); view.Filter = Matches; Results.ItemsSource = view;
        timer.Tick += (_, _) => { timer.Stop(); Refresh(); }; ready = true; Refresh();
    }
    private static StreamReader Resource(string name) => new(typeof(SymbolWindow).Assembly.GetManifestResourceStream("font_displayer." + name) ?? throw new InvalidOperationException("Missing symbol data: " + name));
    private bool Matches(object obj)
    {
        var item = (SymbolEntry)obj;
        if (FontFilter.SelectedIndex > 0 && !string.Equals(FontFilter.SelectedItem as string, item.FontName, StringComparison.OrdinalIgnoreCase)) return false;
        var query = Search.Text.Trim();
        return query.Length == 0 || query.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word => item.SearchText.Contains(word, StringComparison.CurrentCultureIgnoreCase));
    }
    private void SearchChanged(object sender, RoutedEventArgs e) { if (!ready) return; timer.Stop(); timer.Start(); }
    private void Refresh() { view?.Refresh(); Status.Text = $"{view?.Cast<object>().Count() ?? 0} symbols  ·  Search includes installed Wingdings, Webdings, and Segoe UI Symbol fonts."; }
    private void CopyCharacter(object sender, RoutedEventArgs e) { if (sender is Button { Tag: SymbolEntry item }) Copy(item.Character, $"Copied {item.FontName} character. Select {item.FontName} after pasting."); }
    private void CopyUnicode(object sender, RoutedEventArgs e) { if (sender is Button { Tag: SymbolEntry item }) Copy(item.UnicodeCharacter, "Copied the standard Unicode equivalent."); }
    private void Copy(string value, string message) { try { Clipboard.SetText(value); Status.Text = message; } catch (System.Runtime.InteropServices.ExternalException) { Status.Text = "Could not access the clipboard. Please try again."; } }
}
