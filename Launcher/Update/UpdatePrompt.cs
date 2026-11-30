using Android.App;
using Android.Content;
using Google.Android.Material.Dialog;
using System;
using System.Text.RegularExpressions;
using Xamarin.Essentials;

namespace Launcher.Update;

/// <summary>
/// "Update available" popup shown when the launcher opens and a newer release exists on this fork's
/// GitHub. Shown once per new version; the Home card keeps showing the update after that.
/// </summary>
internal static class UpdatePrompt
{
    const string PromptedVersionPrefKey = "launcher_update_prompted_version";
    const int MaxNotesLength = 1200;

    static bool _checkedThisSession;

    public static async void ShowIfAvailable(Activity activity)
    {
        if (_checkedThisSession || Connectivity.NetworkAccess != NetworkAccess.Internet)
            return;
        _checkedThisSession = true;

        LauncherRelease release;
        try
        {
            release = await LauncherUpdateChecker.GetLatestAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine("Update prompt: check failed: " + ex.Message);
            return; // quiet: the Home card offers a manual check
        }

        if (release == null || !release.IsNewerThanInstalled)
            return;
        if (Preferences.Get(PromptedVersionPrefKey, "") == release.Version.ToString())
            return;
        if (activity.IsFinishing || activity.IsDestroyed)
            return;

        Preferences.Set(PromptedVersionPrefKey, release.Version.ToString());
        Show(activity, release);
    }

    static void Show(Activity activity, LauncherRelease release)
    {
        var message = $"Version {release.Version} is out (you have {LauncherUpdateChecker.InstalledVersion}).";
        var notes = PlainText(release.Notes);
        if (notes.Length > 0)
            message += "\n\n" + notes;

        new MaterialAlertDialogBuilder(activity)
            .SetTitle("Update available")
            .SetMessage(message)
            .SetPositiveButton("Download", (s, e) => Open(activity, release.DownloadUrl))
            .SetNegativeButton("Later", (s, e) => { })
            .Show();
    }

    public static void Open(Context context, string url)
    {
        if (!LauncherUpdateChecker.IsOwnUrl(url))
            url = LauncherUpdateChecker.ReleasesUrl;
        try
        {
            context.StartActivity(new Intent(Intent.ActionView, Android.Net.Uri.Parse(url)));
        }
        catch (ActivityNotFoundException)
        {
            ToastNotifyTool.Notify("No app can open this link");
        }
    }

    /// <summary>Release notes are Markdown; the dialog shows plain text, trimmed to a readable length.</summary>
    static string PlainText(string markdown)
    {
        var text = markdown ?? "";
        text = Regex.Replace(text, @"^#{1,6}\s*", "", RegexOptions.Multiline);   // headings
        text = Regex.Replace(text, @"\*\*|__|`", "");                             // bold, code
        text = Regex.Replace(text, @"^\s*[-*]\s+", "• ", RegexOptions.Multiline); // list items
        text = Regex.Replace(text, @"\[([^\]]+)\]\([^)]+\)", "$1");               // links -> text
        text = Regex.Replace(text, @"\n{3,}", "\n\n").Trim();
        return text.Length <= MaxNotesLength ? text : text[..MaxNotesLength].TrimEnd() + "…";
    }
}
