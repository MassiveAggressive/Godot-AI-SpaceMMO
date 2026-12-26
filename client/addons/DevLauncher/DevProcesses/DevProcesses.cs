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
/// Starts and stops the local servers (the zone servers of <see cref="DevZone.All"/> and the account API), extra game
/// clients and load-test bots for testing. The servers need the local PostgreSQL service, which Windows starts on its
/// own.
/// <para>
/// Process ids are kept in <c>.dev/processes.txt</c> rather than in memory: the editor reloads C# code after each
/// build, which wipes this object, while the processes keep running. No output is read through pipes either
/// (that needs background threads, which block the reload); each zone server writes its own log in <c>.dev</c>.
/// </para>
/// <para>
/// Building runs in the background so the editor does not freeze: <see cref="StartServer"/> starts
/// <c>dotnet build</c> of <c>SpaceMMO.Servers.slnf</c> (servers and bots; errors go to <c>.dev/build.log</c>,
/// written as UTF-8) and <see cref="PollBuild"/>, called regularly by the panel, launches the servers once the
/// build is over. The build's pid is kept in <c>.dev/build.pending</c> for the same reload reason.
/// </para>
/// </summary>
public sealed class DevProcesses
{
    private const string ApiKind = "api";
    private const string ClientKind = "client";
    private const string BotsKind = "bots";
    /// <summary>How long a zone server may take to save everyone and exit before it is killed.</summary>
    private const int ZoneStopTimeoutMs = 8000;

    public string RepoRoot { get; }
    public string ClientDir { get; }
    public string DevDir { get; }
    public string BotsLogPath { get; }
    public string ApiLogPath { get; }
    /// <summary>Written by the drone FPS benchmark (<c>Core/Dev/DroneBenchmark</c>).</summary>
    public string BenchmarkLogPath { get; }

    private readonly string _processFile;
    private readonly string _buildPendingFile;
    private readonly string _buildLogPath;
    private readonly string _serversFilter;
    private readonly string _serverExe;
    private readonly string _serverProcessName;
    private readonly string _apiExe;
    private readonly string _apiProcessName;
    private readonly string _botsExe;
    private readonly string _botsProcessName;
    private readonly string _godotExe;
    private readonly string _godotProcessName;

    public DevProcesses()
    {
        ClientDir = ProjectSettings.GlobalizePath("res://").TrimEnd('/', '\\');
        RepoRoot = Path.GetDirectoryName(ClientDir)!;
        DevDir = Path.Combine(RepoRoot, ".dev");
        BotsLogPath = Path.Combine(DevDir, "bots.log");
        ApiLogPath = Path.Combine(DevDir, "api.log");
        BenchmarkLogPath = Path.Combine(DevDir, "benchmark.log");
        _processFile = Path.Combine(DevDir, "processes.txt");
        _buildPendingFile = Path.Combine(DevDir, "build.pending");
        _buildLogPath = Path.Combine(DevDir, "build.log");

        _serversFilter = Path.Combine(RepoRoot, "SpaceMMO.Servers.slnf");
        (_serverProcessName, _serverExe) = Program("server", "SpaceMMO.ZoneServer");
        (_apiProcessName, _apiExe) = Program("server", "SpaceMMO.AccountApi");
        (_botsProcessName, _botsExe) = Program("tools", "SpaceMMO.Bots");

        _godotExe = OS.GetExecutablePath();
        _godotProcessName = Path.GetFileNameWithoutExtension(_godotExe);
    }

    /// <summary>Port of the local account API (<see cref="NetConfig.DefaultAccountApiUrl"/>).</summary>
    public static int ApiPort => new Uri(NetConfig.DefaultAccountApiUrl).Port;

    public const int DatabasePort = 5432;

    /// <summary>The log file of a zone server.</summary>
    public string ZoneLogPath(DevZone zone) => Path.Combine(DevDir, zone.LogFile);

    /// <summary>True if anything (ours or not) listens on the zone server's port.</summary>
    public static bool IsZonePortOpen(DevZone zone) =>
        IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners().Any(endpoint => endpoint.Port == zone.Port);

    public static bool IsAnyZonePortOpen() => DevZone.All.Any(IsZonePortOpen);

    public static bool IsApiPortOpen() => IsTcpPortOpen(ApiPort);

    /// <summary>True if PostgreSQL (or anything) listens on its port.</summary>
    public static bool IsDatabasePortOpen() => IsTcpPortOpen(DatabasePort);

    /// <summary>Every zone server and the API are listening.</summary>
    public static bool AreServersUp() => DevZone.All.All(IsZonePortOpen) && IsApiPortOpen();

    private static bool IsTcpPortOpen(int port) =>
        IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(endpoint => endpoint.Port == port);

    private (string Name, string Exe) Program(string folder, string project) =>
        (project, Path.Combine(RepoRoot, folder, project, "bin", "Debug", "net10.0",
            project + (OperatingSystem.IsWindows() ? ".exe" : "")));

    public int? OwnZonePid(DevZone zone) => Load().FirstOrDefault(e => e.Kind == zone.Kind)?.Pid;

    private static bool IsZoneKind(string kind) => DevZone.All.Any(zone => zone.Kind == kind);

    public int? OwnApiPid => Load().FirstOrDefault(e => e.Kind == ApiKind)?.Pid;

    public int ClientCount => Load().Count(e => e.Kind == ClientKind);

    public int BotProcessCount => Load().Count(e => e.Kind == BotsKind);

    /// <summary>True while a background build is still running.</summary>
    public bool IsBuilding => ReadPending() is { } pending && IsAlive(pending.Pid, "dotnet");

    /// <summary>
    /// Builds the servers and bots, then starts the zone servers and the account API. With <paramref name="wait"/>
    /// false the build runs in the background and <see cref="PollBuild"/> finishes the job. Returns a log message.
    /// </summary>
    public string StartServer(bool wait)
    {
        var message = "";
        if (IsAnyZonePortOpen() || IsApiPortOpen())
        {
            if (AreServersUp() && DevZone.All.All(zone => OwnZonePid(zone) is not null) && OwnApiPid is { } apiPid)
                return $"Sunucular zaten çalışıyor (oyun PID {string.Join(", ", DevZone.All.Select(z => OwnZonePid(z)))}, API PID {apiPid}).";
            foreach (var zone in DevZone.All)
                if (OwnZonePid(zone) is null && IsZonePortOpen(zone))
                    return $"UDP {zone.Port} başka bir süreç tarafından kullanılıyor; dışarıdan başlatılmış bir sunucu olabilir.";
            if (OwnApiPid is null && IsApiPortOpen())
                return $"TCP {ApiPort} başka bir süreç tarafından kullanılıyor; dışarıdan başlatılmış bir API olabilir.";
            message = StopServer() + "\n"; // only one of ours is up: start both afresh
        }
        if (IsBuilding) return "Bir derleme zaten sürüyor, bitince tekrar dene.";
        if (!IsDatabasePortOpen())
            message += $"Uyarı: veritabanı (PostgreSQL, TCP {DatabasePort}) çalışmıyor görünüyor; API açılamayabilir.\n";

        message += StopStrayServers();
        return message + Build(wait, "Sunucular derleniyor (editör donmaz, bitince kendiliğinden başlar)...");
    }

    /// <summary>
    /// Starts <paramref name="count"/> load-test bots in one background process that logs to
    /// <see cref="BotsLogPath"/>. They get their tickets from the local account API. The bots are built together
    /// with the servers.
    /// </summary>
    public string StartBots(int count)
    {
        if (!AreServersUp()) return "Önce sunucuyu başlat.";
        if (IsBuilding) return "Bir derleme zaten sürüyor, bitince tekrar dene.";
        if (!File.Exists(_botsExe)) return "Yük botları derlenmemiş; sunucuyu yeniden başlat.";
        return LaunchBots(count);
    }

    public string StopBots()
    {
        var entries = Load();
        var bots = entries.Where(e => e.Kind == BotsKind).ToList();
        foreach (var bot in bots) Kill(bot);
        Save(entries.Except(bots));
        return bots.Count == 0 ? "Çalışan yük botu yok." : "Yük botları kapatıldı.";
    }

    /// <summary>If a background build has just finished, starts what it was for (or reports the errors).</summary>
    public string? PollBuild()
    {
        if (ReadPending() is not { } pending || IsAlive(pending.Pid, "dotnet")) return null;
        File.Delete(_buildPendingFile);
        return FinishBuild(succeeded: null);
    }

    /// <summary>Starts <c>dotnet build</c> of the servers and bots.</summary>
    private string Build(bool wait, string startedMessage)
    {
        Directory.CreateDirectory(DevDir);
        File.Delete(_buildLogPath);
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
        foreach (var arg in new[]
                 {
                     "build", _serversFilter, "-nologo", "-v", "q",
                     $"-flp:logfile={_buildLogPath};errorsonly;encoding=utf-8",
                 })
            start.ArgumentList.Add(arg);

        using var process = Process.Start(start);
        if (process is null) return "dotnet bulunamadı.";

        if (wait)
        {
            process.WaitForExit();
            return FinishBuild(process.ExitCode == 0);
        }

        File.WriteAllText(_buildPendingFile, $"{process.Id} servers");
        return startedMessage;
    }

    private (int Pid, string Then)? ReadPending()
    {
        if (!File.Exists(_buildPendingFile)) return null;
        var parts = File.ReadAllText(_buildPendingFile).Trim().Split(' ', 2);
        return parts.Length == 2 && int.TryParse(parts[0], out var pid) ? (pid, parts[1]) : null;
    }

    /// <summary>
    /// After a build: launches the servers or returns the errors. Without an exit code (background build, which may
    /// have outlived a C# reload) the error log decides.
    /// </summary>
    private string FinishBuild(bool? succeeded)
    {
        var errors = File.Exists(_buildLogPath) ? File.ReadAllText(_buildLogPath).Trim() : "";
        var ok = succeeded ?? (errors.Length == 0 && File.Exists(_serverExe) && File.Exists(_apiExe));
        if (!ok) return "Sunucular derlenemedi:\n" + (errors.Length > 0 ? errors : "(hata kaydı yok)");
        return LaunchApi() + "\n" + string.Join("\n", DevZone.All.Select(LaunchZone));
    }

    private string LaunchBots(int count)
    {
        var batch = BotProcessCount + 1;
        var start = new ProcessStartInfo(_botsExe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(_botsExe)!,
        };
        foreach (var arg in new[] { "--count", count.ToString(), "--prefix", $"Yuk{batch}_", "--log-file", BotsLogPath })
            start.ArgumentList.Add(arg);

        using var process = Process.Start(start);
        if (process is null) return "Yük botları başlatılamadı.";
        Save(Load().Append(new Entry(BotsKind, process.Id)));
        return $"{count} yük botu başlatıldı (saniyede 50 bağlanır). Ölçümler her 10 sn'de kayda düşer.";
    }

    /// <summary>
    /// Starts the account API in the Development environment (which maps the bots' ticket endpoint). It creates
    /// or updates the database tables on start and logs to <see cref="ApiLogPath"/>.
    /// </summary>
    private string LaunchApi()
    {
        Directory.CreateDirectory(DevDir);
        var start = new ProcessStartInfo(_apiExe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(_apiExe)!,
        };
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.ArgumentList.Add("--log-file");
        start.ArgumentList.Add(ApiLogPath);

        using var process = Process.Start(start);
        if (process is null) return "Hesap API'si başlatılamadı.";
        Save(Load().Append(new Entry(ApiKind, process.Id)));
        return $"Hesap API'si başlatıldı (PID {process.Id}, {NetConfig.DefaultAccountApiUrl}).";
    }

    /// <summary>Starts one zone server for its maps; it finds the others through the map directory.</summary>
    private string LaunchZone(DevZone zone)
    {
        Directory.CreateDirectory(DevDir);
        var start = new ProcessStartInfo(_serverExe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(_serverExe)!,
        };
        foreach (var arg in new[]
                 {
                     "--port", zone.Port.ToString(), "--maps", zone.Maps, "--name", zone.Name,
                     "--log-file", ZoneLogPath(zone), "--stop-file", Path.Combine(DevDir, zone.StopFile),
                     "--dev", // test credits, test XP and every line open
                     "--xp-factor", "10", // skills rise faster while testing (docs/TEST-NOTLARI.md)
                     "--job-speed", "60", // an hour of production takes a minute
                 })
            start.ArgumentList.Add(arg);

        using var process = Process.Start(start);
        if (process is null) return $"Oyun sunucusu {zone.Name} başlatılamadı.";
        Save(Load().Append(new Entry(zone.Kind, process.Id)));
        return $"Oyun sunucusu {zone.Name} başlatıldı (PID {process.Id}, UDP {zone.Port}: {zone.MapNames}).";
    }

    /// <summary>
    /// Stops servers and bots running from this project's build folders that this panel does not know about (e.g.
    /// left over from a test run): they lock the files the build has to overwrite.
    /// </summary>
    private string StopStrayServers()
    {
        var stopped = new List<int>();
        StopStray(_serverProcessName, _serverExe, stopped);
        StopStray(_apiProcessName, _apiExe, stopped);
        StopStray(_botsProcessName, _botsExe, stopped);
        return stopped.Count == 0
            ? ""
            : $"Derlemeyi kilitleyen eski süreçler kapatıldı (PID {string.Join(", ", stopped)}).\n";
    }

    private static void StopStray(string processName, string exe, List<int> stopped)
    {
        foreach (var process in Process.GetProcessesByName(processName))
        {
            using (process)
            {
                try
                {
                    if (!string.Equals(process.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase))
                        continue;
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(3000);
                    stopped.Add(process.Id);
                }
                catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // exited meanwhile, or not ours to inspect
                }
            }
        }
    }

    /// <summary>Stops the zone servers, the account API and the load-test bots that use them.</summary>
    public string StopServer()
    {
        var entries = Load();
        var servers = entries.Where(e => IsZoneKind(e.Kind) || e.Kind is ApiKind or BotsKind).ToList();
        if (servers.Count == 0)
            return IsAnyZonePortOpen() || IsApiPortOpen()
                ? "Bu panelin başlatmadığı bir sunucu çalışıyor; onu başlattığın yerden kapat."
                : "Sunucular zaten kapalı.";

        // Ask every zone server to stop first, then wait: they save their players at the same time.
        var zones = servers.Where(e => IsZoneKind(e.Kind)).ToList();
        foreach (var zone in zones)
            File.WriteAllText(Path.Combine(DevDir, DevZone.All.First(z => z.Kind == zone.Kind).StopFile), "");
        var saved = true;
        foreach (var zone in zones) saved &= WaitForZoneServer(zone);
        foreach (var other in servers.Where(e => !IsZoneKind(e.Kind))) Kill(other);
        Save(entries.Except(servers));
        return saved ? "Sunucular durduruldu." : "Sunucular durduruldu (oyun sunucusu zamanında kapanmadı, son ilerleme kaydedilmemiş olabilir).";
    }

    /// <summary>
    /// Waits a little for a zone server asked to shut down through its stop file (it saves every online pilot
    /// first). Kills it if it does not exit in time. Returns false in that case.
    /// </summary>
    private bool WaitForZoneServer(Entry server)
    {
        if (!IsAlive(server)) return true;
        try
        {
            using var process = Process.GetProcessById(server.Pid);
            if (process.WaitForExit(ZoneStopTimeoutMs)) return true;
        }
        catch (ArgumentException)
        {
            return true; // already gone
        }
        Kill(server);
        return false;
    }

    /// <summary>
    /// Starts another game client. Headless clients have no window and just add a ship to the map. With
    /// <paramref name="travel"/> the autopilot warps from planet to planet and through the portals instead of hunting.
    /// </summary>
    public string StartClient(string playerName, bool headless, bool autopilot, bool travel = false)
    {
        var start = new ProcessStartInfo(_godotExe) { UseShellExecute = false, CreateNoWindow = headless };
        start.ArgumentList.Add("--path");
        start.ArgumentList.Add(ClientDir);
        if (headless) start.ArgumentList.Add("--headless");
        start.ArgumentList.Add("--");
        start.ArgumentList.Add($"--name={playerName}");
        start.ArgumentList.Add("--default-window"); // ignore the player's saved window size and full screen
        if (autopilot) start.ArgumentList.Add(travel ? "--autopilot=jump" : "--autopilot");

        using var process = Process.Start(start);
        if (process is null) return "İstemci başlatılamadı.";
        Save(Load().Append(new Entry(ClientKind, process.Id)));
        return $"'{playerName}' başlatıldı ({(headless ? "penceresiz" : "pencereli")}{(travel ? ", sistemleri geziyor" : autopilot ? ", otomatik pilot" : "")}).";
    }

    /// <summary>
    /// Opens the offline drone FPS benchmark in its own window (no server needed); it closes itself when done and
    /// writes its results to <see cref="BenchmarkLogPath"/>.
    /// </summary>
    public string StartBenchmark()
    {
        var start = new ProcessStartInfo(_godotExe) { UseShellExecute = false };
        foreach (var arg in new[] { "--path", ClientDir, "res://Core/Dev/DroneBenchmark/DroneBenchmark.tscn", "--", "--default-window", "--quit-when-done" })
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start);
        if (process is null) return "FPS testi başlatılamadı.";
        Save(Load().Append(new Entry(ClientKind, process.Id)));
        return "FPS testi açıldı (yaklaşık 1,5 dakika sürer; sonuçlar buraya yazılır, pencere bitince kapanır).";
    }

    /// <summary>Opens the drone formation editor (<c>Core/Dev/FormationEditor</c>) in its own window; no server needed.</summary>
    public string StartFormationEditor()
    {
        var start = new ProcessStartInfo(_godotExe) { UseShellExecute = false };
        foreach (var arg in new[] { "--path", ClientDir, "res://Core/Dev/FormationEditor/FormationEditor.tscn", "--", "--default-window" })
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start);
        if (process is null) return "Formasyon editörü başlatılamadı.";
        Save(Load().Append(new Entry(ClientKind, process.Id)));
        return "Formasyon editörü açıldı. Değişiklikler hemen kaydedilir; açık oyun bir saniye içinde gösterir.";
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
        StopServer();
        foreach (var entry in Load()) Kill(entry);
        Save([]);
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

    private string ExpectedName(Entry entry) => entry.Kind switch
    {
        _ when IsZoneKind(entry.Kind) => _serverProcessName,
        ApiKind => _apiProcessName,
        BotsKind => _botsProcessName,
        _ => _godotProcessName,
    };

    private bool IsAlive(Entry entry) => IsAlive(entry.Pid, ExpectedName(entry));

    private static bool IsAlive(int pid, string expectedName)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited && process.ProcessName == expectedName;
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
