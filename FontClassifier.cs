using System.Text.RegularExpressions;

namespace font_displayer;

// Suggestions are deliberately conservative: a family receives a label only when
// its name contains a recognizable cue or it is a known Windows typeface.
internal static class FontClassifier
{
    private static readonly (string Category, string[] Cues)[] Rules =
    {
        ("fun", new[] { "comic sans", "chiller", "jokerman", "curlz", "ravie", "snap itc", "showcard", "playbill", "juice itc", "kristen", "matura", "party", "balloon", "cartoon", "comic", "fun", "playful" }),
        ("silly", new[] { "comic sans", "jokerman", "curlz", "ravie", "kristen", "matura", "cartoon", "comic", "silly", "goofy" }),
        ("creepy", new[] { "chiller", "creep", "horror", "spooky", "scary", "dracula", "zombie", "blood", "haunted", "gothic horror" }),
        ("handwritten", new[] { "handwriting", "handwritten", "hand", "script", "ink free", "segoe print", "bradley", "kristen", "lucida handwriting", "freestyle", "mistral", "cursive" }),
        ("elegant", new[] { "edwardian", "french script", "palace script", "vivaldi", "kunstler", "bickham", "elegant", "calligraphy", "calligraphic" }),
        ("decorative", new[] { "jokerman", "curlz", "ravie", "chiller", "stencil", "algerian", "broadway", "showcard", "playbill", "decorative", "ornament" }),
        ("monospace", new[] { "consolas", "courier", "cascadia", "lucida console", "monospace", "mono", "typewriter" }),
        ("serif", new[] { "times new roman", "georgia", "garamond", "baskerville", "cambria", "palatino", "book antiqua", "bodoni", "didot", "serif" }),
        ("sans serif", new[] { "arial", "calibri", "aptos", "segoe ui", "verdana", "tahoma", "helvetica", "franklin gothic", "sans" }),
    };
    private static readonly Dictionary<string, string> Synonyms = new(StringComparer.OrdinalIgnoreCase)
    {
        ["playful"] = "fun", ["cheerful"] = "fun", ["whimsical"] = "fun", ["quirky"] = "silly", ["goofy"] = "silly",
        ["scary"] = "creepy", ["spooky"] = "creepy", ["horror"] = "creepy", ["haunted"] = "creepy",
        ["handwriting"] = "handwritten", ["script"] = "handwritten", ["cursive"] = "handwritten",
        ["fancy"] = "elegant", ["formal"] = "elegant", ["ornate"] = "decorative", ["display"] = "decorative",
        ["typewriter"] = "monospace", ["mono"] = "monospace"
    };
    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase) { "a", "an", "the", "font", "fonts", "typeface", "that", "looks", "look", "like", "is", "and", "or", "something", "with", "style", "i", "want", "need", "find", "please", "for", "looking" };

    public static string Classify(string name)
    {
        var lower = name.ToLowerInvariant();
        return string.Join(", ", Rules.Where(rule => rule.Cues.Any(cue => ContainsCue(lower, cue)) &&
            !(rule.Category == "serif" && lower.Contains("sans"))).Select(rule => rule.Category));
    }
    private static bool ContainsCue(string name, string cue) => Regex.IsMatch(name, @"(?<![\p{L}\p{N}])" + Regex.Escape(cue) + @"(?![\p{L}\p{N}])", RegexOptions.CultureInvariant);

    public static bool Matches(string query, string name, string manual, string automatic)
    {
        var all = name + " " + manual + " " + automatic;
        if (all.Contains(query, StringComparison.CurrentCultureIgnoreCase)) return true;
        var words = Regex.Matches(query, @"[\p{L}\p{N}]+") .Select(m => m.Value).Where(w => !StopWords.Contains(w)).ToArray();
        if (words.Length == 0) return false;
        // A descriptive phrase matches if every meaningful word is present, either
        // directly or through one of the supported plain-English synonyms.
        return words.All(word => all.Contains(word, StringComparison.CurrentCultureIgnoreCase) ||
            (Synonyms.TryGetValue(word, out var category) && (automatic + " " + manual).Contains(category, StringComparison.OrdinalIgnoreCase)));
    }
}

