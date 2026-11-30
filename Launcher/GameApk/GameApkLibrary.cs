using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Launcher.GameApk;

/// <summary>
/// On-disk library of imported game APKs: one folder per entry (APK files + meta.json) and an
/// active.json naming the entry the game runs from (or <see cref="StoreId"/> for the store install).
///
/// Lives in the external files dir on purpose: the game's InitializeRunner moves everything from the
/// internal files dir to the external one on every launch, so big files kept internally get duplicated.
/// </summary>
internal static class GameApkLibrary
{
    /// <summary>Active id meaning "use the Play Store / Galaxy Store install".</summary>
    public const string StoreId = "store";

    const string MetaFileName = "meta.json";
    const string ActiveFileName = "active.json";

    public static string RootDir => Path.Combine(FileTool.ExternalFilesDir, "Game APKs");
    public static string ImportTempDir => Path.Combine(RootDir, ".import-tmp");
    static string ActiveFilePath => Path.Combine(RootDir, ActiveFileName);

    sealed class ActiveState
    {
        public string ActiveId { get; set; } = StoreId;
    }

    public static List<GameApkEntry> List()
    {
        if (!Directory.Exists(RootDir))
            return new List<GameApkEntry>();

        return Directory.GetDirectories(RootDir)
            .Where(dir => !Path.GetFileName(dir).StartsWith('.'))
            .Select(ReadMeta)
            .Where(entry => entry != null && entry.ApkFiles().Length > 0)
            .OrderByDescending(entry => entry.ImportedAtUtc)
            .ToList();
    }

    public static GameApkEntry Get(string id)
    {
        if (string.IsNullOrEmpty(id) || id == StoreId)
            return null;
        var dir = Path.Combine(RootDir, id);
        return Directory.Exists(dir) ? ReadMeta(dir) : null;
    }

    public static void Save(GameApkEntry entry)
    {
        Directory.CreateDirectory(entry.DirPath);
        File.WriteAllText(Path.Combine(entry.DirPath, MetaFileName),
            JsonConvert.SerializeObject(entry, Formatting.Indented));
    }

    /// <summary>Moves a folder of validated APK files into the library as a new entry.</summary>
    public static GameApkEntry Add(string sourceDir, string sourceFileName, GameApkRoles roles)
    {
        var id = NewId();
        var entry = GameApkEntry.Create(id, sourceFileName, roles,
            Directory.GetFiles(sourceDir, "*.apk").Sum(p => new FileInfo(p).Length));
        Directory.CreateDirectory(RootDir);
        Directory.Move(sourceDir, entry.DirPath);
        entry.Description = entry.DefaultDescription;
        Save(entry);
        return entry;
    }

    public static void Delete(string id)
    {
        var entry = Get(id);
        if (entry == null)
            return;
        if (ActiveId == id)
            SetActive(StoreId);
        Directory.Delete(entry.DirPath, true);
    }

    public static string ActiveId
    {
        get
        {
            try
            {
                if (File.Exists(ActiveFilePath))
                    return JsonConvert.DeserializeObject<ActiveState>(File.ReadAllText(ActiveFilePath))?.ActiveId ?? StoreId;
            }
            catch (Exception ex)
            {
                Console.WriteLine("GameApkLibrary: bad active.json: " + ex.Message);
            }
            return StoreId;
        }
    }

    public static void SetActive(string id)
    {
        Directory.CreateDirectory(RootDir);
        File.WriteAllText(ActiveFilePath, JsonConvert.SerializeObject(new ActiveState { ActiveId = id ?? StoreId }));
    }

    public static long TotalSizeBytes => List().Sum(e => e.SizeBytes);

    static string NewId() => DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..4];

    static GameApkEntry ReadMeta(string dir)
    {
        try
        {
            var entry = JsonConvert.DeserializeObject<GameApkEntry>(File.ReadAllText(Path.Combine(dir, MetaFileName)));
            if (entry != null)
                entry.Id = Path.GetFileName(dir);
            return entry;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"GameApkLibrary: bad meta in {dir}: {ex.Message}");
            return null;
        }
    }
}
