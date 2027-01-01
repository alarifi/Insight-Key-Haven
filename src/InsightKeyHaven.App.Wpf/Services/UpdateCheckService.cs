using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.App.Wpf.Services;

public sealed record UpdateCheckResult(
    bool Success,
    bool UpdateAvailable,
    string LatestVersion,
    string ReleaseUrl,
    string Message
);

public static class UpdateCheckService
{
    public const string CurrentVersion = "0.8.1";
    public const string GitHubLatestApiUrl = "https://api.github.com/repos/InsightSoftwareHub/Insight-Key-Haven/releases/latest";
    public const string WebsiteReleasesUrl = "https://software.insight-ye.com/";
    public const string GitHubReleasesUrl = "https://github.com/InsightSoftwareHub/Insight-Key-Haven/releases";

    public static async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken ct = default)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("InsightKeyHaven/0.8.1");
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

            using var resp = await http.GetAsync(GitHubLatestApiUrl, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(
                    false,
                    false,
                    CurrentVersion,
                    GitHubReleasesUrl,
                    $"Could not check GitHub Releases (HTTP {(int)resp.StatusCode}). Visit {WebsiteReleasesUrl} or GitHub.");
            }

            string json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            string tag = doc.RootElement.TryGetProperty("tag_name", out var t) ? (t.GetString() ?? CurrentVersion) : CurrentVersion;
            string htmlUrl = doc.RootElement.TryGetProperty("html_url", out var u) ? (u.GetString() ?? GitHubReleasesUrl) : GitHubReleasesUrl;

            string normalizedLatest = tag.Trim().TrimStart('v', 'V');
            bool hasUpdate = Version.TryParse(normalizedLatest, out var latestVer) &&
                             Version.TryParse(CurrentVersion, out var curVer) &&
                             latestVer > curVer;

            string msg = hasUpdate
                ? $"New version available: v{normalizedLatest} (Current: v{CurrentVersion})"
                : $"You are running the latest version (v{CurrentVersion}).";

            return new UpdateCheckResult(true, hasUpdate, normalizedLatest, htmlUrl, msg);
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(
                false,
                false,
                CurrentVersion,
                WebsiteReleasesUrl,
                $"Update check failed: {ex.Message}");
        }
    }
}
