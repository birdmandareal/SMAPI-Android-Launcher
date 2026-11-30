namespace Launcher.GameApk;

internal static class ByteSize
{
    public static string Format(long bytes)
    {
        const double KB = 1024, MB = KB * 1024, GB = MB * 1024;
        if (bytes >= GB) return $"{bytes / GB:0.0} GB";
        if (bytes >= MB) return $"{bytes / MB:0} MB";
        return $"{bytes / KB:0} KB";
    }
}
