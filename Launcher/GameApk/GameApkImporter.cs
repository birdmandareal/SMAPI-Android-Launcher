using Android.App;
using Android.Content;
using Launcher.Tool;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Launcher.GameApk;

/// <summary>
/// Android glue for importing game APKs: the system file picker, "Open with"/"Share" intents,
/// the progress dialog and the description prompt. The file work itself is
/// <see cref="GameApkImportService"/>.
/// </summary>
internal static class GameApkImporter
{
    public const int PickRequestCode = 4711;

    /// <summary>Raised on the UI thread after an import finished (and was described), e.g. to refresh pages.</summary>
    public static event Action Imported;

    public static void StartPicker(Activity activity)
    {
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("*/*"); // bundles have no reliable MIME type; validated by extension
        intent.PutExtra(Intent.ExtraAllowMultiple, true);
        try
        {
            activity.StartActivityForResult(intent, PickRequestCode);
        }
        catch (Exception ex)
        {
            ErrorDialogTool.Show(ex, "No file picker available");
        }
    }

    /// <summary>Forward from Activity.OnActivityResult. Returns true if the result was ours.</summary>
    public static bool HandleActivityResult(Activity activity, int requestCode, Result resultCode, Intent data)
    {
        if (requestCode != PickRequestCode)
            return false;
        if (resultCode == Result.Ok && data != null)
            StartImport(activity, UrisFromPickResult(data));
        return true;
    }

    /// <summary>Handle "Open with" (ACTION_VIEW) or "Share" (ACTION_SEND[_MULTIPLE]). Returns true if handled.</summary>
    public static bool HandleIncomingIntent(Activity activity, Intent intent)
    {
        var uris = UrisFromIncomingIntent(intent);
        if (uris.Count == 0)
            return false;

        // consume it so a recreate doesn't import the same file again
        intent.SetAction(Intent.ActionMain);
        intent.SetData(null);
        intent.RemoveExtra(Intent.ExtraStream);

        StartImport(activity, uris);
        return true;
    }

    static List<Android.Net.Uri> UrisFromPickResult(Intent data)
    {
        var uris = new List<Android.Net.Uri>();
        if (data.ClipData is { } clip)
        {
            for (int i = 0; i < clip.ItemCount; i++)
                if (clip.GetItemAt(i)?.Uri is { } uri)
                    uris.Add(uri);
        }
        else if (data.Data != null)
        {
            uris.Add(data.Data);
        }
        return uris;
    }

    static List<Android.Net.Uri> UrisFromIncomingIntent(Intent intent)
    {
        var uris = new List<Android.Net.Uri>();
        if (intent == null)
            return uris;

        if (intent.Action == Intent.ActionView && intent.Data != null)
        {
            uris.Add(intent.Data);
        }
        else if (intent.Action == Intent.ActionSend && intent.GetParcelableExtra(Intent.ExtraStream) is Android.Net.Uri uri)
        {
            uris.Add(uri);
        }
        else if (intent.Action == Intent.ActionSendMultiple && intent.GetParcelableArrayListExtra(Intent.ExtraStream) is { } list)
        {
            uris.AddRange(list.OfType<Android.Net.Uri>());
        }
        return uris;
    }

    static void StartImport(Activity activity, List<Android.Net.Uri> uris)
    {
        if (uris.Count == 0)
            return;

        TaskTool.Run(activity, async () =>
        {
            TaskTool.SetTitle("Importing game APK");
            var sources = uris.Select(uri => ToImportSource(activity, uri)).ToList();

            GameApkEntry entry;
            try
            {
                entry = GameApkImportService.Import(sources, new DialogProgress());
            }
            catch (ImportException ex)
            {
                TaskTool.Fail(ex.Message);
                return;
            }

            GameApkLibrary.SetActive(entry.Id);
            GameApkTool.Reload();
            ReportResult(entry);
            await Task.Delay(500);

            TaskTool.CloseBusyDialog(); // close before the next dialog
            TaskTool.RunMainThread(() => AskDescription(entry));
        });
    }

    static void ReportResult(GameApkEntry entry)
    {
        TaskTool.NewLine($"Version: {entry.VersionName}  ({ByteSize.Format(entry.SizeBytes)})");
        if (!entry.IsStardewPackage)
            TaskTool.NewLine($"Warning: package '{entry.PackageName}' is not Stardew Valley");
        if (entry.Version < GameApkTool.SupportMinimumGameVersion)
            TaskTool.NewLine($"Warning: minimum supported version is {GameApkTool.SupportMinimumGameVersion}");
        TaskTool.NewLine("Done");
    }

    static void AskDescription(GameApkEntry entry)
    {
        DialogTool.ShowTextInput("Describe this APK",
            "Shown in the APK manager, so you can tell your APKs apart.",
            entry.Description,
            onSave: text =>
            {
                entry.Description = text?.Trim() ?? "";
                GameApkLibrary.Save(entry);
                Imported?.Invoke();
            },
            onCancel: () => Imported?.Invoke());
    }

    static ImportSource ToImportSource(Context context, Android.Net.Uri uri)
    {
        string name = uri.LastPathSegment ?? "game.apk";
        long size = -1;
        try
        {
            using var cursor = context.ContentResolver.Query(uri, new[] { "_display_name", "_size" }, null, null, null);
            if (cursor != null && cursor.MoveToFirst())
            {
                int nameIndex = cursor.GetColumnIndex("_display_name");
                int sizeIndex = cursor.GetColumnIndex("_size");
                if (nameIndex >= 0 && !cursor.IsNull(nameIndex))
                    name = cursor.GetString(nameIndex);
                if (sizeIndex >= 0 && !cursor.IsNull(sizeIndex))
                    size = cursor.GetLong(sizeIndex);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"GameApkImporter: query {uri} failed: {ex.Message}");
        }

        return new ImportSource(Path.GetFileName(name), size, () => context.ContentResolver.OpenInputStream(uri));
    }

    /// <summary>Shows import progress in the busy dialog, throttled to whole-percent changes.</summary>
    sealed class DialogProgress : IProgress<ImportProgress>
    {
        int _lastPercent = -1;

        public void Report(ImportProgress value)
        {
            if (value.Message != null)
                TaskTool.NewLine(value.Message);

            int percent = value.Percent;
            if (percent < 0 || percent == _lastPercent)
                return;
            _lastPercent = percent;
            TaskTool.SetProgress(percent,
                $"Importing game APK  {percent}%  ({ByteSize.Format(value.CopiedBytes)} / {ByteSize.Format(value.TotalBytes)})");
        }
    }
}
