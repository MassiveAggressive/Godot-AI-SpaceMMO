#if TOOLS
using System.IO;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// Reads what was appended to a text file since <c>offset</c>; starts over when the file is recreated.
/// Stateless: the caller keeps the offset in a plain field, which the editor preserves across C# reloads
/// (an object holding it would be lost).
/// </summary>
public static class LogTail
{
    public static string? ReadNew(string path, ref long offset)
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length < offset) offset = 0; // file was recreated by a new server
            if (stream.Length == offset) return null;

            stream.Seek(offset, SeekOrigin.Begin);
            using var reader = new StreamReader(stream);
            var text = reader.ReadToEnd();
            offset = stream.Length;
            return text;
        }
        catch (IOException)
        {
            return null; // being written or replaced right now; try again next time
        }
    }
}
#endif
