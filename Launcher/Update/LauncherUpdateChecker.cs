using Octokit;
using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xamarin.Essentials;

namespace Launcher.Update;

/// <summary>Latest launcher release published on this fork's GitHub repository.</summary>
internal sealed record LauncherRelease(Version Version, string Name, string Notes, string PageUrl, string ApkUrl)
{
    public bool IsNewerThanInstalled => Version > LauncherUpdateChecker.InstalledVersion;

    /// <summary>Direct APK download when the release has one, otherwise the release page.</summary>
    public string DownloadUrl => ApkUrl ?? PageUrl;
}

/// <summary>
/// Checks the launcher's own GitHub releases. The repository is fixed here, and only URLs inside it are
/// accepted for downloads, so update prompts can never point users anywhere else.
/// One request per app session, shared by the Home card and the startup popup.
/// </summary>
internal static class LauncherUpdateChecker
{
    public const string Owner = "birdmandareal";
    public const string Repo = "SMAPI-Android-Launcher";
    public const string RepoUrl = "https://github.com/" + Owner + "/" + Repo;
    public const string ReleasesUrl = RepoUrl + "/releases/latest";

    static Task<LauncherRelease> _latest;

    public static Version InstalledVersion =>
        Version.TryParse(AppInfo.VersionString, out var version) ? version : new Version(0, 0, 0);

    /// <summary>
    /// The latest release, or null when the repository has no releases yet.
    /// Throws on network/API errors. Cached for the session unless <paramref name="refresh"/>.
    /// </summary>
    public static Task<LauncherRelease> GetLatestAsync(bool refresh = false)
    {
        if (refresh || _latest == null || _latest.IsFaulted || _latest.IsCanceled)
            _latest = FetchLatestAsync();
        return _latest;
    }

    static async Task<LauncherRelease> FetchLatestAsync()
    {
        var github = new GitHubClient(new ProductHeaderValue(Repo));
        Release release;
        try
        {
            release = await github.Repository.Release.GetLatest(Owner, Repo);
        }
        catch (NotFoundException)
        {
            return null; // no releases published yet
        }

        var version = ParseTagVersion(release.TagName)
            ?? throw new InvalidOperationException($"Release tag '{release.TagName}' has no version number");

        var apk = release.Assets?.FirstOrDefault(a => a.Name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase));
        return new LauncherRelease(
            version,
            string.IsNullOrWhiteSpace(release.Name) ? release.TagName : release.Name,
            release.Body ?? "",
            IsOwnUrl(release.HtmlUrl) ? release.HtmlUrl : ReleasesUrl,
            IsOwnUrl(apk?.BrowserDownloadUrl) ? apk.BrowserDownloadUrl : null);
    }

    /// <summary>"v2.2.0.1" -> 2.2.0.1; null when the tag has no version number.</summary>
    static Version ParseTagVersion(string tag)
    {
        var match = Regex.Match(tag ?? "", @"\d+(?:\.\d+)+");
        return match.Success && Version.TryParse(match.Value, out var version) ? version : null;
    }

    /// <summary>True only for https URLs inside this repository on github.com.</summary>
    public static bool IsOwnUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
        && uri.AbsolutePath.StartsWith($"/{Owner}/{Repo}/", StringComparison.OrdinalIgnoreCase);
}
