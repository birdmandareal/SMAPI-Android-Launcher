using Newtonsoft.Json.Linq;
using Launcher.Tool;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Launcher.UI;

internal static class ModInstaller
{
    public static string ModsDirPath = Path.Combine(FileTool.ExternalFilesDir, "Mods");
    public static Version GetMinGameVersion(JObject manifest)
    {
        try
        {
            return new Version(manifest["MinimumGameVersion"].ToString());
        }
        catch
        {
            return null;
        }
    }
    public static Version GetMinSMAPIVersion(JObject manifest)
    {
        try
        {
            return new Version(manifest["MinimumApiVersion"].ToString());
        }
        catch
        {
            return null;
        }
    }
    public static bool AssertModISupport(JObject manifest)
    {
        if (SMAPIInstaller.IsInstalled is false)
        {
            ToastNotifyTool.Notify("Can't check mod, please install SMAPI first!!");
            return false;
        }

        //must be 1.6++
        var minGameVersion = GetMinGameVersion(manifest);
        if (minGameVersion != null && minGameVersion < new Version(1, 6, 0))
        {
            ToastNotifyTool.Notify("Not support for game version 1.6");
            return false;
        }

        //check smapi must be 4.0.00++
        var minSMAPIVersion = GetMinSMAPIVersion(manifest);
        if (minSMAPIVersion != null & minSMAPIVersion < new Version(4, 0, 0))
        {
            ToastNotifyTool.Notify("Not support for game version 1.6");
            return false;
        }

        bool isContentPack = manifest.ContainsKey("ContentPackFor");
        return true;
    }

    /// <summary>True when the zip holds at least one SMAPI mod (a manifest.json) and is not a game APK bundle.</summary>
    public static bool IsModZip(string zipFilePath)
    {
        try
        {
            using var zip = ZipFile.OpenRead(zipFilePath);
            bool hasManifest = zip.Entries.Any(e => e.Name == ModTool.ManifiestFileName);
            bool hasApk = zip.Entries.Any(e => e.FullName.EndsWith(".apk", StringComparison.OrdinalIgnoreCase));
            return hasManifest && !hasApk;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    /// <summary>
    /// Installs a single mod or a mod pack from a zip into the Mods folder.
    /// Returns a dialog title and summary; throws <see cref="InvalidDataException"/> if the zip has no manifest.json.
    /// </summary>
    public static (string Title, string Summary) InstallZip(string zipFilePath, string zipName = null)
    {
        zipName ??= Path.GetFileName(zipFilePath);
        using var zip = ZipFile.OpenRead(zipFilePath);
        var manifestEntries = zip.Entries.Where(entry => entry.Name == ModTool.ManifiestFileName).ToArray();
        if (manifestEntries.Length == 0)
            throw new InvalidDataException($"'{zipName}' has no manifest.json, so it isn't a SMAPI mod.");

        // a manifest at the zip root means the mod files aren't inside a folder: give them one
        bool rootManifest = manifestEntries.Any(entry => entry.FullName == ModTool.ManifiestFileName);
        var outputDir = rootManifest
            ? Path.Combine(ModsDirPath, Path.GetFileNameWithoutExtension(zipName))
            : ModsDirPath;
        ExtractModZipFile(zipName, zip, outputDir);

        if (manifestEntries.Length != 1)
        {
            var pack = new StringBuilder();
            pack.AppendLine("Mod zip: " + zipName);
            pack.AppendLine("");
            pack.AppendLine("List mods: " + manifestEntries.Length);
            for (int i = 0; i < manifestEntries.Length; i++)
            {
                var modDir = manifestEntries[i].FullName.Replace($"/{ModTool.ManifiestFileName}", "");
                pack.AppendLine($"[{i + 1}]: {new DirectoryInfo(modDir).Name}");
            }
            return ("Installed Mod Pack", pack.ToString());
        }

        var manifestJson = JObject.Parse(ReadManifest(manifestEntries[0]));
        var log = new StringBuilder();
        log.AppendLine($"Name: {manifestJson["Name"]}");
        log.AppendLine($"Version: {manifestJson["Version"]}");
        log.AppendLine($"Author: {manifestJson["Author"]}");

        var minGameVersion = GetMinGameVersion(manifestJson);
        if (minGameVersion != null)
            log.AppendLine($"Minimum Game Version: " + minGameVersion);

        var minSMAPIVersion = GetMinSMAPIVersion(manifestJson);
        if (minSMAPIVersion != null)
            log.AppendLine($"Minimum SMAPI Version: " + minSMAPIVersion);

        return ("Installed Mod", log.ToString());
    }

    public static async void OnClickInstallMod(Action OnInstalledCallback = null)
    {
        try
        {
            var pickFile = await FilePickerTool.PickZipFile();
            if (pickFile == null)
                return;

            var (title, summary) = InstallZip(pickFile.FullPath, pickFile.FileName);
            DialogTool.Show(title, summary);
            OnInstalledCallback?.Invoke();
        }
        catch (InvalidDataException ex)
        {
            ToastNotifyTool.Notify(ex.Message);
        }
        catch (Exception ex)
        {
            ErrorDialogTool.Show(ex);
        }
    }

    public static void ExtractModZipFile(string zipFilePath, ZipArchive zip, string outputDir)
    {
        //fix bug
        //if you have file with name == zip.fileNameWithoutExtension
        //example exist file "SpaceCore" 
        var fileNameNoExtens = new FileInfo(zipFilePath).Name.Replace(".zip", "");
        var checkFileExist = Path.Combine(outputDir, fileNameNoExtens);
        if (File.Exists(checkFileExist))
            File.Delete(checkFileExist);

        zip.ExtractToDirectory(outputDir, true);
    }
    public static string ReadManifest(ZipArchiveEntry entry)
    {
        string result;
        using (StreamReader reader = new StreamReader(entry.Open()))
        {
            result = reader.ReadToEnd();
        }
        return result;
    }
    internal static bool TryDeleteMod(string folderPath, bool cleaupParentFolder = false)
    {
        try
        {
            // check if is root Mods
            if (ModsDirPath == folderPath)
                return false;

            if (Directory.Exists(folderPath) is false)
                return false;

            Directory.Delete(folderPath, true);

            //clean up folder parent if need
            if (cleaupParentFolder)
            {
                var parentDir = Directory.GetParent(folderPath).FullName;
                if (parentDir != ModsDirPath)
                {
                    var dirs = Directory.GetDirectories(parentDir);
                    if (dirs.Length == 0)
                        Directory.Delete(parentDir, true);
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            ErrorDialogTool.Show(ex);
            return true;
        }
    }
}
