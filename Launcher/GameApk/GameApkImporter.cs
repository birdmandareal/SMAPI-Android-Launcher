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
/// Android glue for importing game APKs: the system file picker, the progress dialog and the description prompt. The file work itself is
/// <see cref="GameApkImportService"/>. "Open with" / "Share" files arrive through IncomingFileRouter.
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
            StartImport(activity, ContentFileTool.UrisFromPickResult(data)
                .Select(uri => ToImportSource(activity, ContentFileTool.Describe(activity, uri))).ToList());
        return true;
    }

    /// <summary>Imports the files as a new library entry, in a busy dialog.</summary>
    public static void StartImport(Activity activity, IReadOnlyList<ImportSource> sources)
    {
        if (sources.Count > 0)
            TaskTool.Run(activity, () => RunImport(activity, sources));
    }

    /// <summary>The import itself, for callers already inside a <see cref="TaskTool"/> task.</summary>
    public static async Task RunImport(Activity activity, IReadOnlyList<ImportSource> sources)
    {
        TaskTool.SetTitle("Importing game APK");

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

    public static ImportSource ToImportSource(Context context, ContentFile file) =>
        new(file.Name, file.Size, () => file.Open(context));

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
