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
/// Starts and stops the local servers (zone server and account API), extra game clients and load-test bots for
/// testing. The servers need the local PostgreSQL service, which Windows starts on its own.
/// <para>
/// Process ids are kept in <c>.dev/processes.txt</c> rather than in memory: the editor reloads C# code after each
/// build, which wipes this object, while the processes keep running. No output is read through pipes either
/// (that needs background threads, which block the reload); the server writes its log to <c>.dev/zone.log</c>.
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
    private const string ServerKind = "server";
    private const string ApiKind = "api";
    private const string ClientKind = "client";
    private const string BotsKind = "bots";
    /// <summary>How long a zone server may take to save everyone and exit before it is killed.</summary>
    private const int ZoneStopTimeoutMs = 8000;

    public string RepoRoot { get; }
    public string ClientDir { get; }
    public string DevDir { get; }
    public string ServerLogPath { get; }
    public string BotsLogPath { get; }
    public string ApiLogPath { get; }

    private readonly string _processFile;
    private readonly string _buildPendingFile;
    private readonly string _buildLogPath;
    private readonly string _serverStopFile;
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
        ServerLogPath = Path.Combine(DevDir, "zone.log");
        BotsLogPath = Path.Combine(DevDir, "bots.log");
        ApiLogPath = Path.Combine(DevDir, "api.log");
        _processFile = Path.Combine(DevDir, "processes.txt");
        _buildPendingFile = Path.Combine(DevDir, "build.pending");
        _buildLogPath = Path.Combine(DevDir, "build.log");
        _serverStopFile = Path.Combine(DevDir, "zone.stop");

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

    /// <summary>True if anything (ours or not) listens on the zone server port.</summary>
    public static bool IsServerPortOpen() =>
        IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners()
            .Any(endpoint => endpoint.Port == NetConfig.DefaultZonePort);

    public static bool IsApiPortOpen() => IsTcpPortOpen(ApiPort);

    /// <summary>True if PostgreSQL (or anything) listens on its port.</summary>
    public static bool IsDatabasePortOpen() => IsTcpPortOpen(DatabasePort);

    /// <summary>Both servers are listening.</summary>
    public static bool AreServersUp() => IsServerPortOpen() && IsApiPortOpen();

    private static bool IsTcpPortOpen(int port) =>
        IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(endpoint => endpoint.Port == port);

    private (string Name, string Exe) Program(string folder, string project) =>
        (project, Path.Combine(RepoRoot, folder, project, "bin", "Debug", "net10.0",
            project + (OperatingSystem.IsWindows() ? ".exe" : "")));

    public int? OwnServerPid => Load().FirstOrDefault(e => e.Kind == ServerKind)?.Pid;

    public int? OwnApiPid => Load().FirstOrDefault(e => e.Kind == ApiKind)?.Pid;

    public int ClientCount => Load().Count(e => e.Kind == ClientKind);

    public int BotProcessCount => Load().Count(e => e.Kind == BotsKind);

    /// <summary>True while a background build is still running.</summary>
    public bool IsBuilding => ReadPending() is { } pending && IsAlive(pending.Pid, "dotnet");

    /// <summary>
    /// Builds the servers and bots, then starts the zone server and the account API. With <paramref name="wait"/>
    /// false the build runs in the background and <see cref="PollBuild"/> finishes the job. Returns a log message.
    /// </summary>
    public string StartServer(bool wait)
    {
        var message = "";
        if (IsServerPortOpen() || IsApiPortOpen())
        {
            if (AreServersUp() && OwnServerPid is { } pid && OwnApiPid is { } apiPid)
                return $"Sunucular zaten çalışıyor (oyun PID {pid}, API PID {apiPid}).";
            if (OwnServerPid is null && IsServerPortOpen())
                return $"UDP {NetConfig.DefaultZonePort} başka bir süreç tarafından kullanılıyor; dışarıdan başlatılmış bir sunucu olabilir.";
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

        File.WriteAllText(_buildPendingFile, $"{process.Id} {ServerKind}");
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
        return LaunchApi() + "\n" + LaunchServer();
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

    private string LaunchServer()
    {
        Directory.CreateDirectory(DevDir);
        var start = new ProcessStartInfo(_serverExe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(_serverExe)!,
        };
        start.ArgumentList.Add("--log-file");
        start.ArgumentList.Add(ServerLogPath);
        start.ArgumentList.Add("--stop-file");
        start.ArgumentList.Add(_serverStopFile);
        start.ArgumentList.Add("--dev"); // test credits from the hangar window

        using var process = Process.Start(start);
        if (process is null) return "Sunucu başlatılamadı.";
        Save(Load().Append(new Entry(ServerKind, process.Id)));
        return $"Oyun sunucusu başlatıldı (PID {process.Id}).";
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

    /// <summary>Stops the zone server, the account API and the load-test bots that use them.</summary>
    public string StopServer()
    {
        var entries = Load();
        var servers = entries.Where(e => e.Kind is ServerKind or ApiKind or BotsKind).ToList();
        if (servers.Count == 0)
            return IsServerPortOpen() || IsApiPortOpen()
                ? "Bu panelin başlatmadığı bir sunucu çalışıyor; onu başlattığın yerden kapat."
                : "Sunucular zaten kapalı.";

        var saved = true;
        foreach (var server in servers.Where(e => e.Kind == ServerKind)) saved &= StopZoneServer(server);
        foreach (var other in servers.Where(e => e.Kind != ServerKind)) Kill(other);
        Save(entries.Except(servers));
        return saved ? "Sunucular durduruldu." : "Sunucular durduruldu (oyun sunucusu zamanında kapanmadı, son ilerleme kaydedilmemiş olabilir).";
    }

    /// <summary>
    /// Asks the zone server to shut down through its stop file, so it saves every online pilot first, and waits a
    /// little for it. Kills it if it does not exit in time. Returns false in that case.
    /// </summary>
    private bool StopZoneServer(Entry server)
    {
        if (!IsAlive(server)) return true;
        try
        {
            using var process = Process.GetProcessById(server.Pid);
            File.WriteAllText(_serverStopFile, "");
            if (process.WaitForExit(ZoneStopTimeoutMs)) return true;
        }
        catch (ArgumentException)
        {
            return true; // already gone
        }
        Kill(server);
        return false;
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
        ServerKind => _serverProcessName,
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
