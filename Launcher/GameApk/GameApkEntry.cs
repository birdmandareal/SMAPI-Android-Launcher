using Newtonsoft.Json;
using System;
using System.IO;
using System.Linq;

namespace Launcher.GameApk;

/// <summary>One imported game APK (a single APK or a split set) stored in <see cref="GameApkLibrary"/>.</summary>
internal sealed class GameApkEntry
{
    public string Id { get; set; } = "";
    /// <summary>Short title shown in the APK manager.</summary>
    public string Description { get; set; } = "";
    /// <summary>Free-form multi-line notes (mods it works with, where it came from, ...).</summary>
    public string Notes { get; set; } = "";
    public string VersionName { get; set; } = "";
    public string PackageName { get; set; } = "";
    public string SourceFileName { get; set; } = "";
    public long SizeBytes { get; set; }
    public DateTime ImportedAtUtc { get; set; }

    // file names inside the entry folder, found at import time so startup doesn't rescan the zips
    public string BaseApkFile { get; set; } = "";
    public string AssembliesApkFile { get; set; } = "";
    public string ContentApkFile { get; set; } = "";

    [JsonIgnore] public string DirPath => Path.Combine(GameApkLibrary.RootDir, Id);
    [JsonIgnore] public string DisplayName => string.IsNullOrWhiteSpace(Description) ? SourceFileName : Description;
    [JsonIgnore] public bool IsStardewPackage => GameApkInspector.IsStardewPackage(PackageName);
    [JsonIgnore] public Version Version => GameApkInspector.ParseVersion(VersionName);

    [JsonIgnore] public string DefaultDescription => $"Stardew Valley {VersionName}".Trim();

    public string[] ApkFiles() => Directory.Exists(DirPath)
        ? Directory.GetFiles(DirPath, "*.apk").OrderBy(p => p, StringComparer.Ordinal).ToArray()
        : Array.Empty<string>();

    /// <summary>Absolute path of one of this entry's files, or null if missing.</summary>
    public string ResolveFile(string fileName)
    {
        if (string.IsNullOrEmpty(fileName))
            return null;
        var path = Path.Combine(DirPath, fileName);
        return File.Exists(path) ? path : null;
    }

    /// <summary>Builds an entry from inspected APKs. Roles must already be validated.</summary>
    public static GameApkEntry Create(string id, string sourceFileName, GameApkRoles roles, long sizeBytes) => new()
    {
        Id = id,
        VersionName = roles.Info?.VersionName ?? "",
        PackageName = roles.Info?.PackageName ?? "",
        SourceFileName = sourceFileName,
        SizeBytes = sizeBytes,
        ImportedAtUtc = DateTime.UtcNow,
        BaseApkFile = Path.GetFileName(roles.BaseApk),
        AssembliesApkFile = Path.GetFileName(roles.AssembliesApk),
        ContentApkFile = Path.GetFileName(roles.ContentApk),
    };
}
