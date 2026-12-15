using System.Net.Http;
using System.Text.Json;

namespace Lecksplorer.Core.Services;

public static class UpdateChecker
{
    public sealed record UpdateResult(bool HasUpdate, string Message, string? Url);

    /// <summary>Compares the running version with a small JSON document: {"version":"3.5.0","url":"..."}.</summary>
    public static async Task<UpdateResult> CheckAsync(string url, Version current, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(url))
            return new UpdateResult(false, "No update server is configured.", null);

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(7) };
            var json = await http.GetStringAsync(url, ct);
            using var doc = JsonDocument.Parse(json);
            var versionText = doc.RootElement.TryGetProperty("version", out var v) ? v.GetString() : null;
            var link = doc.RootElement.TryGetProperty("url", out var u) ? u.GetString() : null;
            if (!Version.TryParse(versionText, out var latest))
                return new UpdateResult(false, "The update server returned no valid version.", link);

            return latest > current
                ? new UpdateResult(true, $"Lecksplorer {latest} is available.", link)
                : new UpdateResult(false, "You have the latest version.", link);
        }
        catch (Exception ex)
        {
            return new UpdateResult(false, "Update check failed: " + ex.Message, null);
        }
    }

    public static Version CurrentVersion =>
        (System.Reflection.Assembly.GetEntryAssembly() ?? typeof(UpdateChecker).Assembly).GetName().Version
        ?? new Version(1, 0, 0, 0);
}
