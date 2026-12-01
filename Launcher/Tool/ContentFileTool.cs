using Android.Content;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Launcher.Tool;

/// <summary>A file handed to the app as a content:// URI (picker result, "Open with", "Share").</summary>
internal sealed record ContentFile(Android.Net.Uri Uri, string Name, long Size)
{
    public string Extension => Path.GetExtension(Name).ToLowerInvariant();

    public Stream Open(Context context) => context.ContentResolver.OpenInputStream(Uri);

    public void CopyTo(Context context, string destPath)
    {
        using var input = Open(context) ?? throw new IOException("Cannot open " + Name);
        using var output = new FileStream(destPath, FileMode.Create, FileAccess.Write);
        input.CopyTo(output);
    }
}

internal static class ContentFileTool
{
    /// <summary>Display name and size (-1 when unknown) of a content URI.</summary>
    public static ContentFile Describe(Context context, Android.Net.Uri uri)
    {
        string name = uri.LastPathSegment ?? "file";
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
            Console.WriteLine($"ContentFileTool: query {uri} failed: {ex.Message}");
        }
        return new ContentFile(uri, Path.GetFileName(name), size);
    }

    /// <summary>URIs from a picker result (single or multi-select).</summary>
    public static List<Android.Net.Uri> UrisFromPickResult(Intent data)
    {
        var uris = new List<Android.Net.Uri>();
        if (data?.ClipData is { } clip)
        {
            for (int i = 0; i < clip.ItemCount; i++)
                if (clip.GetItemAt(i)?.Uri is { } uri)
                    uris.Add(uri);
        }
        else if (data?.Data != null)
        {
            uris.Add(data.Data);
        }
        return uris;
    }

    /// <summary>URIs from "Open with" (ACTION_VIEW) or "Share" (ACTION_SEND[_MULTIPLE]).</summary>
    public static List<Android.Net.Uri> UrisFromIncomingIntent(Intent intent)
    {
        var uris = new List<Android.Net.Uri>();
        if (intent == null)
            return uris;

        if (intent.Action == Intent.ActionView && intent.Data != null)
            uris.Add(intent.Data);
        else if (intent.Action == Intent.ActionSend && intent.GetParcelableExtra(Intent.ExtraStream) is Android.Net.Uri uri)
            uris.Add(uri);
        else if (intent.Action == Intent.ActionSendMultiple && intent.GetParcelableArrayListExtra(Intent.ExtraStream) is { } list)
            uris.AddRange(list.OfType<Android.Net.Uri>());
        return uris;
    }

    /// <summary>Marks an incoming intent as handled, so an activity recreate doesn't import its files again.</summary>
    public static void Consume(Intent intent)
    {
        intent.SetAction(Intent.ActionMain);
        intent.SetData(null);
        intent.RemoveExtra(Intent.ExtraStream);
    }
}
