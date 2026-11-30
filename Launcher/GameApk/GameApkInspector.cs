using Android.App;
using Android.Content.PM;
using Android.OS;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace Launcher.GameApk;

/// <summary>Which APK in a set holds what. Paths are null when not found.</summary>
internal sealed class GameApkRoles
{
    public string BaseApk;
    public string AssembliesApk;
    public string ContentApk;
    public PackageInfo Info;

    public bool IsComplete => AssembliesApk != null && ContentApk != null;

    /// <summary>User-facing reason when <see cref="IsComplete"/> is false.</summary>
    public string MissingPartsMessage =>
        "Could not find the game " + (AssembliesApk == null ? "assemblies" : "content (assets/Content)") +
        " in the selected file(s). If your APK is split, select the base APK together with " +
        "split_config.arm64_v8a.apk and the content split, or pick the .apks/.xapk bundle.";
}

/// <summary>
/// Reads Stardew Valley APKs: finds the assembly store and assets/Content by looking inside the zips
/// (instead of assuming the Play Store split layout), and reads version/package info.
/// </summary>
internal static class GameApkInspector
{
    public const string StardewPackagePrefix = "com.chucklefish.stardewvalley";

    public static bool IsStardewPackage(string packageName) =>
        packageName?.StartsWith(StardewPackagePrefix, StringComparison.Ordinal) == true;

    /// <summary>Lenient version parse: repacked APKs may use names like "1.6.15.3-mod".</summary>
    public static Version ParseVersion(string versionName)
    {
        var match = Regex.Match(versionName ?? "", @"\d+(?:\.\d+)+");
        return match.Success && Version.TryParse(match.Value, out var v) ? v : new Version(0, 0, 0, 0);
    }

    public static GameApkRoles Inspect(IList<string> apks)
    {
        var roles = new GameApkRoles();
        string anyAssemblies = null;
        foreach (var apk in apks)
        {
            var contents = ScanZip(apk);
            if (contents.HasContent && roles.ContentApk == null)
                roles.ContentApk = apk;
            if (contents.HasArm64Assemblies && roles.AssembliesApk == null)
                roles.AssembliesApk = apk;
            if (contents.HasAssemblies && anyAssemblies == null)
                anyAssemblies = apk;
        }
        roles.AssembliesApk ??= anyAssemblies;

        // base APK = the first that parses with a version name; prefer "base" names, avoid split_* / config.*
        foreach (var apk in apks.OrderBy(BaseNameRank))
        {
            var info = GetArchiveInfo(apk);
            if (!string.IsNullOrEmpty(info?.VersionName))
            {
                roles.BaseApk = apk;
                roles.Info = info;
                break;
            }
        }
        roles.BaseApk ??= apks.FirstOrDefault();
        return roles;
    }

    public static PackageInfo GetArchiveInfo(string apkPath)
    {
        if (string.IsNullOrEmpty(apkPath))
            return null;
        try
        {
            var pm = Application.Context.PackageManager;
            return Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu
                ? pm.GetPackageArchiveInfo(apkPath, PackageManager.PackageInfoFlags.Of((long)PackageInfoFlagsLong.None))
                : pm.GetPackageArchiveInfo(apkPath, 0);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"GetPackageArchiveInfo failed for {apkPath}: {ex.Message}");
            return null;
        }
    }

    readonly record struct ZipContents(bool HasContent, bool HasAssemblies, bool HasArm64Assemblies);

    /// <summary>Reads only the zip central directory, so this is cheap even for 400 MB APKs.</summary>
    static ZipContents ScanZip(string apk)
    {
        bool hasContent = false, hasAsm = false, hasArm64Asm = false;
        try
        {
            using var zip = ZipFile.OpenRead(apk);
            foreach (var entry in zip.Entries)
            {
                var name = entry.FullName;
                if (!hasContent && name.StartsWith("assets/Content/", StringComparison.Ordinal))
                    hasContent = true;

                // .NET 8: assemblies*.blob, .NET 9+: lib/<abi>/libassemblies.<abi>.blob.so
                if (name.Contains("assemblies") &&
                    (name.EndsWith(".blob", StringComparison.Ordinal) || name.EndsWith(".blob.so", StringComparison.Ordinal)))
                {
                    hasAsm = true;
                    hasArm64Asm |= name.Contains("arm64");
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to inspect APK {apk}: {ex.Message}");
        }
        return new ZipContents(hasContent, hasAsm, hasArm64Asm);
    }

    static int BaseNameRank(string path)
    {
        var name = Path.GetFileName(path).ToLowerInvariant();
        if (name.Contains("base")) return 0;
        if (name.StartsWith("split") || name.Contains("config.")) return 2;
        return 1;
    }
}
