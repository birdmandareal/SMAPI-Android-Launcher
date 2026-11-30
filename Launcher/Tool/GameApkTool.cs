using Android.App;
using Android.Content.PM;
using Launcher.GameApk;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Launcher;

internal enum GameApkSource
{
    None,
    PlayStore,
    GalaxyStore,
    CustomApk,
}

/// <summary>
/// Resolves which game the launcher runs from: the active <see cref="GameApkLibrary"/> entry, or the
/// Play Store / Galaxy Store install. Exposes the APK paths the cloner extracts from.
/// </summary>
internal static class GameApkTool
{
    public const string GamePlayStorePackageName = "com.chucklefish.stardewvalley";
    public const string GameGalaxyStorePackageName = "com.chucklefish.stardewvalleysamsung";

    sealed class ResolvedGame
    {
        public GameApkSource Source = GameApkSource.None;
        public PackageInfo PackageInfo;
        public GameApkEntry Entry;
        public List<string> ApkFiles = new();
        public string BaseApk;
        public string AssembliesApk;
        public string ContentApk;
    }

    static ResolvedGame _game;
    static ResolvedGame Game => _game ??= Resolve();

    /// <summary>Re-detect the game source. Call after changing the active APK.</summary>
    public static void Reload() => _game = Resolve();

    static ResolvedGame Resolve()
    {
        ResolvedGame game;
        try
        {
            game = ResolveLibraryEntry() ?? ResolveStoreInstall() ?? new ResolvedGame();
        }
        catch (Exception ex)
        {
            Console.WriteLine("GameApkTool.Resolve failed: " + ex);
            game = new ResolvedGame();
        }
        Console.WriteLine($"Game source: {game.Source}, base: {game.BaseApk}, assemblies: {game.AssembliesApk}, content: {game.ContentApk}");
        return game;
    }

    static ResolvedGame ResolveLibraryEntry()
    {
        var entry = GameApkLibrary.Get(GameApkLibrary.ActiveId);
        var apks = entry?.ApkFiles().ToList();
        if (apks == null || apks.Count == 0)
            return null;

        var game = new ResolvedGame
        {
            Source = GameApkSource.CustomApk,
            Entry = entry,
            ApkFiles = apks,
            BaseApk = entry.ResolveFile(entry.BaseApkFile),
            AssembliesApk = entry.ResolveFile(entry.AssembliesApkFile),
            ContentApk = entry.ResolveFile(entry.ContentApkFile),
        };

        // roles are stored at import time; rescan only if the files changed underneath
        if (game.BaseApk == null || game.AssembliesApk == null || game.ContentApk == null)
        {
            var roles = GameApkInspector.Inspect(apks);
            game.BaseApk = roles.BaseApk;
            game.AssembliesApk = roles.AssembliesApk;
            game.ContentApk = roles.ContentApk;
        }

        game.PackageInfo = GameApkInspector.GetArchiveInfo(game.BaseApk);
        return game;
    }

    static ResolvedGame ResolveStoreInstall()
    {
        var info = StorePackageInfo;
        if (info?.ApplicationInfo is not { } appInfo)
            return null;

        var apks = new List<string> { appInfo.PublicSourceDir };
        if (appInfo.SplitPublicSourceDirs is { } splits)
            apks.AddRange(splits);

        var roles = GameApkInspector.Inspect(apks);
        return new ResolvedGame
        {
            Source = info.PackageName == GameGalaxyStorePackageName ? GameApkSource.GalaxyStore : GameApkSource.PlayStore,
            PackageInfo = info,
            ApkFiles = apks,
            BaseApk = appInfo.PublicSourceDir,
            AssembliesApk = roles.AssembliesApk,
            ContentApk = roles.ContentApk,
        };
    }

    public static GameApkSource Source => Game.Source;
    public static bool IsCustomApk => Source == GameApkSource.CustomApk;

    /// <summary>The active library entry when <see cref="IsCustomApk"/>, otherwise null.
    /// Re-read from disk so renames/notes saved after <see cref="Reload"/> are visible.</summary>
    public static GameApkEntry ActiveEntry => Game.Entry == null ? null : GameApkLibrary.Get(Game.Entry.Id) ?? Game.Entry;

    public static PackageInfo CurrentPackageInfo => Game.PackageInfo;

    public static string GameInstalledFromStoreName => Source switch
    {
        GameApkSource.PlayStore => "Play Store",
        GameApkSource.GalaxyStore => "Galaxy Store",
        GameApkSource.CustomApk => "Custom APK",
        _ => "Unknown",
    };

    /// <summary>The store-installed game (Galaxy preferred, as before), regardless of what is active.</summary>
    public static PackageInfo StorePackageInfo =>
        ApkTool.GetPackageInfo(GameGalaxyStorePackageName) ?? ApkTool.GetPackageInfo(GamePlayStorePackageName);

    public static string StoreName(PackageInfo info) =>
        info?.PackageName == GameGalaxyStorePackageName ? "Galaxy Store" : "Play Store";

    /// <summary>True when both the game assemblies and the game content were found in the active APK(s).</summary>
    public static bool IsInstalled =>
        Game.Source != GameApkSource.None && Game.AssembliesApk != null && Game.ContentApk != null;

    public static Android.Content.Context GetContext => Application.Context;
    public static string BaseApkPath => Game.BaseApk;
    public static string Arm64ApkPath => Game.AssembliesApk;
    public static string ContentApkPath => Game.ContentApk;

    /// <summary>Identifies the exact APK files in use, so the cloner re-extracts when they change.</summary>
    public static string ApkSignature
    {
        get
        {
            var sb = new StringBuilder(Game.Source.ToString());
            foreach (var apk in Game.ApkFiles)
            {
                var fi = new FileInfo(apk);
                sb.Append('|').Append(fi.FullName);
                if (fi.Exists)
                    sb.Append(':').Append(fi.Length).Append(':').Append(fi.LastWriteTimeUtc.Ticks);
            }
            return sb.ToString();
        }
    }

    public static Version SupportMinimumGameVersion => new(1, 6, 15, 3);
    public static Version CurrentGameVersion => GameApkInspector.ParseVersion(CurrentPackageInfo?.VersionName);
    public static bool IsGameVersionSupport => CurrentGameVersion >= SupportMinimumGameVersion;
}
