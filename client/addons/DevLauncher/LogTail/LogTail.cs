#if TOOLS
using System;
using System.IO;
using System.Text;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// Reads the whole lines appended to a text file since <c>offset</c>; starts over when the file is recreated.
/// Stateless: the caller keeps the offset where the editor preserves it across C# reloads (an object holding it would
/// be lost).
/// </summary>
public static class LogTail
{
    /// <summary>More than this at once is not read: only its end is.</summary>
    private const int MaxBytes = 512 * 1024;

    public static string? ReadNew(string path, ref long offset)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length == offset) return null;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length < offset) offset = 0; // file was recreated by a new server
            offset = Math.Max(offset, stream.Length - MaxBytes);

            stream.Seek(offset, SeekOrigin.Begin);
            var bytes = new byte[stream.Length - offset];
            var read = stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
            var end = bytes.AsSpan(0, read).LastIndexOf((byte)'\n') + 1; // a line still being written waits
            if (end == 0) return null;
            offset += end;
            return Encoding.UTF8.GetString(bytes, 0, end);
        }
        catch (IOException)
        {
            return null; // being written or replaced right now; try again next time
        }
    }

    /// <summary>The file's length now: from here on only what is written later is read.</summary>
    public static long EndOf(string path) => File.Exists(path) ? new FileInfo(path).Length : 0;
}
#endif
