using Android.App;
using Android.Content;
using Launcher.GameApk;
using Launcher.Tool;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Launcher.UI;

/// <summary>
/// Routes files opened with / shared to the launcher: SMAPI mod zips are installed into the Mods folder,
/// everything else goes to the game APK importer. A .zip can be either, so it is checked for a manifest.json.
/// </summary>
internal static class IncomingFileRouter
{
    /// <summary>Raised on the UI thread after mods were installed from an incoming zip.</summary>
    public static event Action ModsInstalled;

    static string CacheDir => Path.Combine(Application.Context.CacheDir.AbsolutePath, "incoming");

    /// <summary>Handle an "Open with" / "Share" intent. Returns true if it carried files.</summary>
    public static bool Handle(Activity activity, Intent intent)
    {
        var uris = ContentFileTool.UrisFromIncomingIntent(intent);
        if (uris.Count == 0)
            return false;
        ContentFileTool.Consume(intent);

        var files = uris.Select(uri => ContentFileTool.Describe(activity, uri)).ToList();
        if (!files.Any(f => f.Extension == ".zip"))
        {
            GameApkImporter.StartImport(activity, files.Select(f => GameApkImporter.ToImportSource(activity, f)).ToList());
            return true;
        }

        TaskTool.Run(activity, async () =>
        {
            TaskTool.SetTitle("Opening files");
            ResetCache();

            var summaries = new List<(string Title, string Summary)>();
            var apkSources = new List<ImportSource>();
            foreach (var file in files)
            {
                if (file.Extension != ".zip")
                {
                    apkSources.Add(GameApkImporter.ToImportSource(activity, file));
                    continue;
                }

                TaskTool.NewLine("Reading " + file.Name);
                var cached = Path.Combine(CacheDir, file.Name);
                file.CopyTo(activity, cached);
                if (ModInstaller.IsModZip(cached))
                {
                    TaskTool.NewLine("Installing mod from " + file.Name);
                    summaries.Add(ModInstaller.InstallZip(cached, file.Name));
                    File.Delete(cached);
                }
                else if (ContainsApk(cached))
                {
                    // an APK bundle (.zip of split APKs); the importer validates it
                    apkSources.Add(new ImportSource(file.Name, new FileInfo(cached).Length, () => File.OpenRead(cached)));
                }
                else
                {
                    TaskTool.Fail($"'{file.Name}' is neither a SMAPI mod (no manifest.json) nor a Stardew Valley APK bundle.");
                    return;
                }
            }

            if (summaries.Count == 0)
            {
                await GameApkImporter.RunImport(activity, apkSources);
                return;
            }

            TaskTool.CloseBusyDialog();
            TaskTool.RunMainThread(() =>
            {
                ModsInstalled?.Invoke();
                var (title, message) = summaries.Count == 1
                    ? summaries[0]
                    : ($"Installed {summaries.Count} mod zips", string.Join("\n\n", summaries.Select(s => s.Title + "\n" + s.Summary.TrimEnd())));
                DialogTool.Show(title, message,
                    // APKs shared together with mods: import them once the mod dialog is closed
                    onClickYes: () => GameApkImporter.StartImport(activity, apkSources));
            });
        });
        return true;
    }

    static bool ContainsApk(string zipPath)
    {
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            return zip.Entries.Any(e => e.FullName.EndsWith(".apk", StringComparison.OrdinalIgnoreCase));
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    static void ResetCache()
    {
        if (Directory.Exists(CacheDir))
            Directory.Delete(CacheDir, true);
        Directory.CreateDirectory(CacheDir);
    }
}
