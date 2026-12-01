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

            var modZips = new List<string>();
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
                    modZips.Add(cached);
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

            if (modZips.Count > 0 && apkSources.Count > 0)
            {
                TaskTool.Fail("Mods and game APKs were opened together. Open them separately.");
                return;
            }

            if (modZips.Count > 0)
                ModInstaller.InstallModZips(modZips, () => ModsInstalled?.Invoke()); // shows its own result dialog
            else
                await GameApkImporter.RunImport(activity, apkSources);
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
