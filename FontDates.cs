using System.IO;
using System.Windows.Media;

namespace font_displayer;

internal static class FontDates
{
    // Windows does not expose a dependable installation timestamp for every font.
    // For a family with multiple faces, use the most recently modified font file.
    public static Dictionary<string, DateTime> ReadInstalledFontDates()
    {
        var result = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        foreach (var family in Fonts.SystemFontFamilies)
        {
            try
            {
                foreach (var face in family.GetTypefaces())
                {
                    try
                    {
                        if (!face.TryGetGlyphTypeface(out var glyph) || glyph.FontUri is not { IsFile: true } uri) continue;
                        var date = ReadFileDate(uri.LocalPath);
                        if (date.HasValue && (!result.TryGetValue(family.Source, out var previous) || date.Value > previous)) result[family.Source] = date.Value;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or FileFormatException or InvalidOperationException) { }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or FileFormatException or InvalidOperationException) { }
        }
        return result;
    }

    internal static DateTime? ReadFileDate(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            var modified = info.LastWriteTimeUtc;
            if (modified > DateTime.FromFileTimeUtc(0)) return modified;
            var created = info.CreationTimeUtc;
            return created > DateTime.FromFileTimeUtc(0) ? created : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return null; }
    }
}
