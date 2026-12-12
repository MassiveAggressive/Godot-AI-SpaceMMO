namespace SpaceMMO.ZoneServer;

/// <summary>
/// Minimal logger to the console and, optionally, a file (the editor's dev panel shows that file).
/// To be replaced by Serilog in Phase 8. Safe to call from any thread (the database worker logs too).
/// </summary>
public static class Log
{
    private static readonly Lock WriteLock = new();
    private static StreamWriter? _file;

    /// <summary>Written in every line when set, to tell several servers' logs apart.</summary>
    public static string? Tag { get; set; }

    /// <summary>Also writes every line to <paramref name="path"/>, replacing an older file. Others may read it meanwhile.</summary>
    public static void OpenFile(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        _file = new StreamWriter(stream) { AutoFlush = true };
    }

    public static void Info(string message) => Write("INF", message);
    public static void Warn(string message) => Write("WRN", message);
    public static void Error(string message) => Write("ERR", message);

    private static void Write(string level, string message)
    {
        var line = Tag is null
            ? $"{DateTime.Now:HH:mm:ss.fff} [{level}] {message}"
            : $"{DateTime.Now:HH:mm:ss.fff} [{level}] [{Tag}] {message}";
        lock (WriteLock)
        {
            Console.WriteLine(line);
            _file?.WriteLine(line);
        }
    }
}
