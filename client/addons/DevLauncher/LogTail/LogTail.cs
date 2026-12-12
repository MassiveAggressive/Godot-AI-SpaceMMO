#if TOOLS
using System.IO;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>Reads what was appended to a text file since the last call; starts over when the file is recreated.</summary>
public sealed class LogTail(string path)
{
    private long _offset;

    public string? ReadNew()
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length < _offset) _offset = 0; // file was recreated by a new server
            if (stream.Length == _offset) return null;

            stream.Seek(_offset, SeekOrigin.Begin);
            using var reader = new StreamReader(stream);
            var text = reader.ReadToEnd();
            _offset = stream.Length;
            return text;
        }
        catch (IOException)
        {
            return null; // being written or replaced right now; try again next time
        }
    }
}
#endif
