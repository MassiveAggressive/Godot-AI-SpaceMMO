#if TOOLS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using Godot;
using SpaceMMO.Shared.Net;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// Starts and stops the local zone server and extra game clients for testing.
/// <para>
/// Process ids are kept in <c>.dev/processes.txt</c> rather than in memory: the editor reloads C# code after each
/// build, which wipes this object, while the processes keep running. No output is read through pipes either
/// (that needs background threads, which block the reload); the server writes its log to <c>.dev/zone.log</c>.
/// </para>
/// </summary>
public sealed class DevProcesses
{
    private const string ServerKind = "server";
    private const string ClientKind = "client";

    public string RepoRoot { get; }
    public string ClientDir { get; }
    public string DevDir { get; }
    public string ServerLogPath { get; }

    private readonly string _processFile;
    private readonly string _serverProject;
    private readonly string _serverExe;
    private readonly string _serverProcessName;
    private readonly string _godotExe;
    private readonly string _godotProcessName;

    public DevProcesses()
    {
        ClientDir = ProjectSettings.GlobalizePath("res://").TrimEnd('/', '\\');
        RepoRoot = Path.GetDirectoryName(ClientDir)!;
        DevDir = Path.Combine(RepoRoot, ".dev");
        ServerLogPath = Path.Combine(DevDir, "zone.log");
        _processFile = Path.Combine(DevDir, "processes.txt");

        var serverDir = Path.Combine(RepoRoot, "server", "SpaceMMO.ZoneServer");
        _serverProject = Path.Combine(serverDir, "SpaceMMO.ZoneServer.csproj");
        _serverProcessName = "SpaceMMO.ZoneServer";
        _serverExe = Path.Combine(serverDir, "bin", "Debug", "net10.0",
            _serverProcessName + (OperatingSystem.IsWindows() ? ".exe" : ""));

        _godotExe = OS.GetExecutablePath();
        _godotProcessName = Path.GetFileNameWithoutExtension(_godotExe);
    }

    /// <summary>True if anything (ours or not) listens on the zone server port.</summary>
    public static bool IsServerPortOpen() =>
        IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners()
            .Any(endpoint => endpoint.Port == NetConfig.DefaultZonePort);

    public int? OwnServerPid => Load().FirstOrDefault(e => e.Kind == ServerKind)?.Pid;

    public int ClientCount => Load().Count(e => e.Kind == ClientKind);

    /// <summary>Builds the server and starts it in the background. Blocks while building. Returns a log message.</summary>
    public string StartServer()
    {
        if (IsServerPortOpen())
            return OwnServerPid is { } pid
                ? $"Sunucu zaten çalışıyor (PID {pid})."
                : $"UDP {NetConfig.DefaultZonePort} başka bir süreç tarafından kullanılıyor; dışarıdan başlatılmış bir sunucu olabilir.";

        var (built, buildOutput) = BuildServer();
        if (!built)
            return "Sunucu derlenemedi:\n" + buildOutput;

        Directory.CreateDirectory(DevDir);
        var start = new ProcessStartInfo(_serverExe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(_serverExe)!,
        };
        start.ArgumentList.Add("--log-file");
        start.ArgumentList.Add(ServerLogPath);

        using var process = Process.Start(start);
        if (process is null) return "Sunucu başlatılamadı.";
        Save(Load().Append(new Entry(ServerKind, process.Id)));
        return $"Sunucu başlatıldı (PID {process.Id}).";
    }

    public string StopServer()
    {
        var entries = Load();
        var servers = entries.Where(e => e.Kind == ServerKind).ToList();
        if (servers.Count == 0)
            return IsServerPortOpen()
                ? "Bu panelin başlatmadığı bir sunucu çalışıyor; onu başlattığın yerden kapat."
                : "Sunucu zaten kapalı.";

        foreach (var server in servers) Kill(server);
        Save(entries.Except(servers));
        return "Sunucu durduruldu.";
    }

    /// <summary>Starts another game client. Headless clients have no window and just add a ship to the map.</summary>
    public string StartClient(string playerName, bool headless, bool autopilot)
    {
        var start = new ProcessStartInfo(_godotExe) { UseShellExecute = false, CreateNoWindow = headless };
        start.ArgumentList.Add("--path");
        start.ArgumentList.Add(ClientDir);
        if (headless) start.ArgumentList.Add("--headless");
        start.ArgumentList.Add("--");
        start.ArgumentList.Add($"--name={playerName}");
        if (autopilot) start.ArgumentList.Add("--autopilot");

        using var process = Process.Start(start);
        if (process is null) return "İstemci başlatılamadı.";
        Save(Load().Append(new Entry(ClientKind, process.Id)));
        return $"'{playerName}' başlatıldı ({(headless ? "penceresiz" : "pencereli")}{(autopilot ? ", otomatik pilot" : "")}).";
    }

    public string StopClients()
    {
        var entries = Load();
        var clients = entries.Where(e => e.Kind == ClientKind).ToList();
        foreach (var client in clients) Kill(client);
        Save(entries.Except(clients));
        return clients.Count == 0 ? "Kapatılacak istemci yok." : $"{clients.Count} istemci kapatıldı.";
    }

    public void StopAll()
    {
        foreach (var entry in Load()) Kill(entry);
        Save([]);
    }

    private (bool ok, string output) BuildServer()
    {
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        };
        foreach (var arg in new[] { "build", _serverProject, "-nologo", "-v", "q", "-clp:NoSummary;ErrorsOnly" })
            start.ArgumentList.Add(arg);

        using var process = Process.Start(start);
        if (process is null) return (false, "dotnet bulunamadı.");
        var output = process.StandardOutput.ReadToEnd(); // synchronous on purpose: no background threads
        process.WaitForExit();
        return (process.ExitCode == 0, output.Trim());
    }

    private record Entry(string Kind, int Pid);

    /// <summary>Recorded processes that are still alive (a recycled pid with another program's name is dropped).</summary>
    private List<Entry> Load()
    {
        if (!File.Exists(_processFile)) return [];
        var entries = new List<Entry>();
        foreach (var line in File.ReadAllLines(_processFile))
        {
            var parts = line.Split(' ', 2);
            if (parts.Length == 2 && int.TryParse(parts[1], out var pid) && IsAlive(new Entry(parts[0], pid)))
                entries.Add(new Entry(parts[0], pid));
        }
        return entries;
    }

    private void Save(IEnumerable<Entry> entries)
    {
        Directory.CreateDirectory(DevDir);
        File.WriteAllLines(_processFile, entries.Select(e => $"{e.Kind} {e.Pid}"));
    }

    private string ExpectedName(Entry entry) => entry.Kind == ServerKind ? _serverProcessName : _godotProcessName;

    private bool IsAlive(Entry entry)
    {
        try
        {
            using var process = Process.GetProcessById(entry.Pid);
            return !process.HasExited && process.ProcessName == ExpectedName(entry);
        }
        catch (ArgumentException)
        {
            return false; // no such process
        }
    }

    private void Kill(Entry entry)
    {
        if (!IsAlive(entry)) return;
        try
        {
            using var process = Process.GetProcessById(entry.Pid);
            process.Kill(entireProcessTree: true);
            process.WaitForExit(3000);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            // already gone
        }
    }
}
#endif
