using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Launcher.GameApk;

/// <summary>A file to import: name, size (-1 if unknown) and a way to open it.</summary>
internal sealed record ImportSource(string Name, long Size, Func<Stream> Open);

internal readonly record struct ImportProgress(long CopiedBytes, long TotalBytes, string Message)
{
    public int Percent => TotalBytes > 0 ? (int)(CopiedBytes * 100 / TotalBytes) : -1;
}

internal sealed class ImportException(string message) : Exception(message);

/// <summary>
/// Copies APK files/bundles into the library and validates them. No UI here: progress goes to an
/// <see cref="IProgress{T}"/> and failures are <see cref="ImportException"/>s with user-facing messages.
/// </summary>
internal static class GameApkImportService
{
    static readonly string[] BundleExtensions = { ".apks", ".xapk", ".apkm", ".zip" };

    // splits for other ABIs are useless (launcher is arm64 only) and can be large
    static readonly string[] SkipSplitMarkers = { "x86", "armeabi" };

    const int CopyBufferSize = 1024 * 1024;

    public static bool IsSupportedFileName(string name)
    {
        var ext = Path.GetExtension(name ?? "").ToLowerInvariant();
        return ext == ".apk" || BundleExtensions.Contains(ext);
    }

    /// <summary>Imports the sources as one new library entry (not activated).</summary>
    public static GameApkEntry Import(IReadOnlyList<ImportSource> sources, IProgress<ImportProgress> progress)
    {
        if (sources.Count == 0)
            throw new ImportException("No files selected.");
        var unsupported = sources.FirstOrDefault(s => !IsSupportedFileName(s.Name));
        if (unsupported != null)
            throw new ImportException($"Unsupported file '{unsupported.Name}'. Select .apk, .apks, .xapk or .apkm files.");

        var staging = GameApkLibrary.ImportTempDir;
        ResetDirectory(staging);
        try
        {
            CopyAndExtract(sources, staging, progress);

            progress?.Report(new ImportProgress(0, 0, "Checking game files"));
            var apks = Directory.GetFiles(staging, "*.apk").OrderBy(p => p, StringComparer.Ordinal).ToList();
            if (apks.Count == 0)
                throw new ImportException("No APK found in the selected file(s).");

            var roles = GameApkInspector.Inspect(apks);
            if (!roles.IsComplete)
                throw new ImportException(roles.MissingPartsMessage);

            var sourceName = sources.Count == 1 ? sources[0].Name : $"{sources[0].Name} (+{sources.Count - 1} files)";
            return GameApkLibrary.Add(staging, sourceName, roles);
        }
        finally
        {
            if (Directory.Exists(staging))
                Directory.Delete(staging, true);
        }
    }

    static void CopyAndExtract(IReadOnlyList<ImportSource> sources, string destDir, IProgress<ImportProgress> progress)
    {
        long total = sources.Sum(s => Math.Max(0, s.Size));
        long copied = 0;
        var buffer = new byte[CopyBufferSize];

        foreach (var source in sources)
        {
            progress?.Report(new ImportProgress(copied, total, "Copying " + source.Name));
            var dest = Path.Combine(destDir, UniqueName(destDir, source.Name));
            using (var input = source.Open() ?? throw new ImportException("Cannot open " + source.Name))
            using (var output = new FileStream(dest, FileMode.Create, FileAccess.Write))
            {
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    output.Write(buffer, 0, read);
                    copied += read;
                    progress?.Report(new ImportProgress(copied, total, null));
                }
            }

            if (IsBundle(source.Name))
            {
                progress?.Report(new ImportProgress(copied, total, "Extracting " + source.Name));
                ExtractBundle(dest, destDir, progress);
                File.Delete(dest);
            }
        }
    }

    static bool IsBundle(string name) => BundleExtensions.Contains(Path.GetExtension(name).ToLowerInvariant());

    static void ExtractBundle(string bundlePath, string destDir, IProgress<ImportProgress> progress)
    {
        int found = 0;
        try
        {
            using var zip = ZipFile.OpenRead(bundlePath);
            foreach (var entry in zip.Entries)
            {
                if (!entry.FullName.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                    continue;

                var name = Path.GetFileName(entry.FullName);
                var lower = name.ToLowerInvariant();
                if (lower.Contains("config") && SkipSplitMarkers.Any(lower.Contains))
                    continue;

                progress?.Report(new ImportProgress(0, 0, "  - " + name));
                entry.ExtractToFile(Path.Combine(destDir, UniqueName(destDir, name)), overwrite: true);
                found++;
            }
        }
        catch (InvalidDataException)
        {
            throw new ImportException($"'{Path.GetFileName(bundlePath)}' is not a valid bundle (encrypted .apkm bundles are not supported).");
        }

        if (found == 0)
            throw new ImportException("The bundle contains no APK files (encrypted .apkm bundles are not supported).");
    }

    static void ResetDirectory(string dir)
    {
        if (Directory.Exists(dir))
            Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
    }

    static string UniqueName(string dir, string fileName)
    {
        fileName = string.IsNullOrWhiteSpace(fileName) ? "game.apk" : Path.GetFileName(fileName);
        if (!File.Exists(Path.Combine(dir, fileName)))
            return fileName;
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        for (int i = 1; ; i++)
        {
            var candidate = $"{stem}_{i}{ext}";
            if (!File.Exists(Path.Combine(dir, candidate)))
                return candidate;
        }
    }
}
