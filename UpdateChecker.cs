using System.Net.Http;
using System.Text.Json;

namespace font_displayer;

internal sealed record UpdateRelease(Version Version, string Tag, Uri Url);
internal static class UpdateChecker
{
    private const string ApiUrl = "https://api.github.com/repos/kaychoro/font-finder/releases/latest";
    internal static async Task<UpdateRelease?> CheckAsync(HttpClient? client = null)
    {
        using var owned = client == null ? new HttpClient { Timeout = TimeSpan.FromSeconds(10) } : null;
        client ??= owned!;
        using var request = new HttpRequestMessage(HttpMethod.Get, ApiUrl);
        request.Headers.UserAgent.ParseAdd("FontFinder/" + CurrentVersion());
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
        return Parse(json.RootElement, CurrentVersion());
    }
    internal static Version CurrentVersion() => Normalize(typeof(UpdateChecker).Assembly.GetName().Version ?? new Version(0, 0));
    internal static Version Normalize(Version value) => new(value.Major, value.Minor, Math.Max(0, value.Build), Math.Max(0, value.Revision));
    internal static bool ShouldPrompt(UpdateRelease? release, IEnumerable<string>? skipped) =>
        release != null && !(skipped ?? Array.Empty<string>()).Contains(release.Version.ToString(), StringComparer.OrdinalIgnoreCase);
    internal static UpdateRelease? Parse(JsonElement json, Version current)
    {
        if (!json.TryGetProperty("tag_name", out var tagNode) || tagNode.ValueKind != JsonValueKind.String) return null;
        var tag = tagNode.GetString() ?? "";
        if (tag.Contains('-') || !Version.TryParse(tag.TrimStart('v', 'V'), out var parsed)) return null;
        var version = Normalize(parsed);
        if (version <= Normalize(current)) return null;
        if (!json.TryGetProperty("html_url", out var link) || link.ValueKind != JsonValueKind.String || !Uri.TryCreate(link.GetString(), UriKind.Absolute, out var url) ||
            url.Scheme != Uri.UriSchemeHttps || !url.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) ||
            !url.AbsolutePath.StartsWith("/kaychoro/font-finder/releases/tag/", StringComparison.OrdinalIgnoreCase)) return null;
        return new UpdateRelease(version, tag, url);
    }
}
