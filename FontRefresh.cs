using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows.Media;
using Microsoft.Win32;

namespace font_displayer;

internal sealed record FontSnapshot(string Name, string? FileUri, DateTime? DateUtc);
internal static class FontRefresh
{
    internal const string HelperArgument = "--font-finder-enumerate";
    internal static void RunHelper()
    {
        var dates = FontDates.ReadInstalledFontDates();
        var entries = new List<FontSnapshot>();
        foreach (var family in Fonts.SystemFontFamilies)
        {
            string? uri = null;
            try { uri = family.GetTypefaces().Select(face => face.TryGetGlyphTypeface(out var glyph) && glyph.FontUri.IsFile ? glyph.FontUri.AbsoluteUri : null).FirstOrDefault(x => x != null); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or FileFormatException or InvalidOperationException) { }
            entries.Add(new FontSnapshot(family.Source, uri, dates.TryGetValue(family.Source, out var date) ? date : null));
        }
        // Per-user font registrations are not always included in WPF's system collection.
        var names = entries.Select(entry => entry.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        using var registrations = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Fonts");
        if (registrations != null)
        {
            foreach (var key in registrations.GetValueNames())
            {
                if (registrations.GetValue(key) is not string location) continue;
                try
                {
                    var path = Environment.ExpandEnvironmentVariables(location);
                    if (!Path.IsPathFullyQualified(path) || !File.Exists(path)) continue;
                    var fileUri = new Uri(path).AbsoluteUri;
                    foreach (var family in Fonts.GetFontFamilies(fileUri))
                    {
                        var english = System.Windows.Markup.XmlLanguage.GetLanguage("en-US");
                        var name = family.FamilyNames.TryGetValue(english, out var englishName) ? englishName : family.FamilyNames.Values.FirstOrDefault();
                        if (!string.IsNullOrWhiteSpace(name) && names.Add(name)) entries.Add(new FontSnapshot(name, fileUri, FontDates.ReadFileDate(path)));
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or FileFormatException or InvalidOperationException) { }
            }
        }
        using var output = Console.OpenStandardOutput();
        JsonSerializer.Serialize(output, entries);
        output.Flush();
    }
    internal static async Task<List<FontSnapshot>> ReadFreshAsync()
    {
        string executable = Environment.ProcessPath ?? throw new InvalidOperationException("Cannot locate the Font Finder executable.");
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        if (string.Equals(Path.GetFileNameWithoutExtension(executable), "dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "font displayer.dll"));
        start.ArgumentList.Add(HelperArgument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start font enumeration.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            var json = await output; var details = await error;
            if (process.ExitCode != 0) throw new InvalidOperationException("Font enumeration failed. " + details);
            return JsonSerializer.Deserialize<List<FontSnapshot>>(json) ?? throw new InvalidOperationException("Font enumeration returned no data.");
        }
        catch (OperationCanceledException) { throw new TimeoutException("Font refresh timed out."); }
    }
}
