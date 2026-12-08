using Android.Content;
using Android.Widget;
using Launcher.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Xamarin.Essentials;

namespace Launcher.Tool;

/// <summary>
/// Checks installed mods for updates through SMAPI's own web API (the service desktop SMAPI uses),
/// which resolves each mod's UpdateKeys on Nexus, GitHub, ModDrop and CurseForge without API keys.
/// Results are cached per UniqueID together with the installed version they were checked against,
/// so a badge disappears as soon as the mod is updated.
/// </summary>
internal static class ModUpdateTool
{
    const string ApiUrl = "https://smapi.io/api/v4.0.0/mods";
    const string CachePrefKey = "mod_update_cache";
    const string LastCheckPrefKey = "mod_update_last_check_utc_ticks";
    static readonly TimeSpan AutoCheckInterval = TimeSpan.FromHours(6);

    sealed class CachedUpdate
    {
        public string Installed { get; set; }
        public string Version { get; set; }
        public string Url { get; set; }
    }

    static Task<int> _running;

    public static bool IsChecking => _running is { IsCompleted: false };

    public static bool IsAutoCheckDue
    {
        get
        {
            long ticks = Preferences.Get(LastCheckPrefKey, 0L);
            return DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc) > AutoCheckInterval;
        }
    }

    /// <summary>Sets UpdateVersion/UpdateUrl on each mod from the last check. Call on the main thread.</summary>
    public static void ApplyCache(IEnumerable<ModInfo> mods)
    {
        var cache = LoadCache();
        foreach (var mod in mods)
        {
            mod.UpdateVersion = null;
            mod.UpdateUrl = null;

            if (string.IsNullOrEmpty(mod.UniqueID) || cache.TryGetValue(mod.UniqueID, out var entry) is false)
                continue;

            // ติดตั้งเวอร์ชันใหม่ไปแล้ว ผลเช็คเก่าใช้ไม่ได้
            if (entry.Installed != mod.modVersion)
                continue;

            mod.UpdateVersion = entry.Version;
            mod.UpdateUrl = entry.Url;
        }
    }

    /// <summary>
    /// Asks the SMAPI API about every mod and stores the result. Returns how many mods have an update.
    /// Throws on network/API errors. Concurrent calls share one request.
    /// </summary>
    public static Task<int> CheckAsync(IEnumerable<ModInfo> mods)
    {
        if (IsChecking)
            return _running;

        var snapshot = mods.Where(m => !string.IsNullOrEmpty(m.UniqueID)).ToArray();
        _running = Task.Run(() => CheckCoreAsync(snapshot));
        return _running;
    }

    static async Task<int> CheckCoreAsync(ModInfo[] mods)
    {
        if (mods.Length == 0)
        {
            SaveCache(new Dictionary<string, CachedUpdate>());
            return 0;
        }

        var request = new JObject
        {
            ["mods"] = new JArray(mods.Select(mod => new JObject
            {
                ["id"] = mod.UniqueID,
                ["updateKeys"] = new JArray(mod.UpdateKeys),
                ["installedVersion"] = mod.modVersion,
            })),
            ["apiVersion"] = ThreePart(SMAPIInstaller.GetCurrentVersion(), "4.3.2"),
            ["gameVersion"] = ThreePart(GameApkTool.CurrentGameVersion, "1.6.15"),
            ["platform"] = "Android",
            ["includeExtendedMetadata"] = false,
        };

        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        using var content = new StringContent(request.ToString(Formatting.None), Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(ApiUrl, content).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var results = JArray.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));

        var cache = new Dictionary<string, CachedUpdate>(StringComparer.OrdinalIgnoreCase);
        foreach (var result in results.OfType<JObject>())
        {
            string id = result["id"]?.ToString();
            if (result["suggestedUpdate"] is not JObject update || string.IsNullOrEmpty(id))
                continue;

            var mod = mods.FirstOrDefault(m => string.Equals(m.UniqueID, id, StringComparison.OrdinalIgnoreCase));
            string version = update["version"]?.ToString();
            if (mod is null || string.IsNullOrEmpty(version))
                continue;

            cache[id] = new CachedUpdate
            {
                Installed = mod.modVersion,
                Version = version,
                Url = update["url"]?.ToString(),
            };
        }

        SaveCache(cache);
        Preferences.Set(LastCheckPrefKey, DateTime.UtcNow.Ticks);
        Console.WriteLine($"Mod update check: {mods.Length} mods, {cache.Count} with updates");
        return cache.Count;
    }

    /// <summary>Opens the mod's download page (only http/https links from the API).</summary>
    public static void OpenDownloadPage(Context context, ModInfo mod)
    {
        string url = mod.UpdateUrl;
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) is false
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            Toast.MakeText(context, $"No download page for {mod.NameUIText}", ToastLength.Short)?.Show();
            return;
        }

        try
        {
            context.StartActivity(new Intent(Intent.ActionView, Android.Net.Uri.Parse(url)));
        }
        catch (Exception)
        {
            Toast.MakeText(context, "No app can open this link", ToastLength.Short)?.Show();
        }
    }

    // SMAPI API ใช้ semver 3 ส่วน (เวอร์ชัน Android อย่าง 4.3.2.5 / 1.6.15.3 ส่งตรง ๆ ไม่ได้)
    static string ThreePart(Version version, string fallback) =>
        version is null || version.Major <= 0
            ? fallback
            : $"{version.Major}.{Math.Max(0, version.Minor)}.{Math.Max(0, version.Build)}";

    static Dictionary<string, CachedUpdate> LoadCache()
    {
        try
        {
            string json = Preferences.Get(CachePrefKey, string.Empty);
            if (json.Length > 0)
            {
                var stored = JsonConvert.DeserializeObject<Dictionary<string, CachedUpdate>>(json);
                if (stored is not null)
                    return new Dictionary<string, CachedUpdate>(stored, StringComparer.OrdinalIgnoreCase);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("Mod update cache unreadable, ignoring: " + ex.Message);
        }

        return new Dictionary<string, CachedUpdate>(StringComparer.OrdinalIgnoreCase);
    }

    static void SaveCache(Dictionary<string, CachedUpdate> cache) =>
        Preferences.Set(CachePrefKey, JsonConvert.SerializeObject(cache));
}
