namespace SpaceMMO.Bots;

/// <summary>Timestamped lines to the console and, if opened, to a file another program can read meanwhile.</summary>
public static class BotLog
{
    private static StreamWriter? _file;

    public static void OpenFile(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        _file = new StreamWriter(stream) { AutoFlush = true };
    }

    public static void Info(string message)
    {
        var line = $"{DateTime.Now:HH:mm:ss.fff} [BOT] {message}";
        Console.WriteLine(line);
        _file?.WriteLine(line);
    }
}
