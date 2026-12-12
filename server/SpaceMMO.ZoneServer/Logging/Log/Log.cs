namespace SpaceMMO.ZoneServer;

/// <summary>Minimal console logger; to be replaced by Serilog in Phase 8.</summary>
public static class Log
{
    public static void Info(string message) => Write("INF", message);
    public static void Warn(string message) => Write("WRN", message);
    public static void Error(string message) => Write("ERR", message);

    private static void Write(string level, string message) =>
        Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} [{level}] {message}");
}
