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
/// build is over. The build's pid is kept in <c>.dev/build.pending</c> for the same reload reason. Stopping works the
/// same way (<see cref="BeginStop"/>, <see cref="PollStop"/>, <c>.dev/stop.pending</c>): the zone servers need a moment
/// to save their pilots.
/// </para>
/// </summary>
public sealed class DevProcesses
{
    public const string ApiKind = "api";
    /// <summary>A game window to play in.</summary>
    public const string WindowKind = "client";
    /// <summary>A game client without a window, flown by the autopilot.</summary>
    public const string TestPlayerKind = "test";
    /// <summary>A process of load-test bots.</summary>
    public const string BotsKind = "bots";
    /// <summary>The benchmark or the formation editor: closes with the editor, but is not a player.</summary>
    private const string ToolKind = "tool";
    private const string BotsName = "Yuk";
    /// <summary>How long a zone server may take to save everyone and exit before it is killed.</summary>
    private const int ZoneStopTimeoutMs = 8000;
    /// <summary>A stop this long overdue was left by an editor closed meanwhile.</summary>
    private const int StaleStopMs = 60_000;
    private const string RestartWord = "restart";

    public string RepoRoot { get; }
    public string ClientDir { get; }
    public string DevDir { get; }
    public string ApiLogPath { get; }
    /// <summary>Written by the drone FPS benchmark (<c>Core/Dev/DroneBenchmark</c>).</summary>
    public string BenchmarkLogPath { get; }

    private readonly string _processFile;
    private readonly string _buildPendingFile;
    private readonly string _stopPendingFile;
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
    private readonly List<string> _startedLogs = [];
    private readonly List<string> _crashes = [];

    public DevProcesses()
    {
        ClientDir = ProjectSettings.GlobalizePath("res://").TrimEnd('/', '\\');
        RepoRoot = Path.GetDirectoryName(ClientDir)!;
        DevDir = Path.Combine(RepoRoot, ".dev");
        ApiLogPath = Path.Combine(DevDir, "api.log");
        BenchmarkLogPath = Path.Combine(DevDir, "benchmark.log");
        _processFile = Path.Combine(DevDir, "processes.txt");
        _buildPendingFile = Path.Combine(DevDir, "build.pending");
        _stopPendingFile = Path.Combine(DevDir, "stop.pending");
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

    private const string ApiName = "Hesap API";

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

    /// <summary>The log file of a process of load-test bots: one each, since two would overwrite each other's lines.</summary>
    public string BotsLogPath(DevProcess bots) =>
        Path.Combine(DevDir, bots.Name is BotsName + "1" or BotsKind ? "bots.log" : $"bots-{bots.Name[BotsName.Length..]}.log");

    /// <summary>
    /// Everything the screen shows, asked from the system once: the ports, the running processes and what is going on.
    /// </summary>
    public DevSnapshot TakeSnapshot()
    {
        var processes = Load();
        var network = IPGlobalProperties.GetIPGlobalProperties();
        var udp = network.GetActiveUdpListeners().Select(endpoint => endpoint.Port).ToHashSet();
        var tcp = network.GetActiveTcpListeners().Select(endpoint => endpoint.Port).ToHashSet();
        var servers = DevZone.All
            .Select(zone => new DevServer(zone.Kind, udp.Contains(zone.Port), processes.Find(p => p.Kind == zone.Kind)))
            .Append(new DevServer(ApiKind, tcp.Contains(ApiPort), processes.Find(p => p.Kind == ApiKind)))
            .ToList();
        return new DevSnapshot(servers, tcp.Contains(DatabasePort), IsBuilding, IsStopping, processes);
    }

    /// <summary>The logs of the processes started since the last call: they begin anew and are read from their start.</summary>
    public IReadOnlyList<string> TakeStartedLogs() => Take(_startedLogs);

    /// <summary>The servers found dead since the last call although nobody stopped them.</summary>
    public IReadOnlyList<string> TakeCrashes() => Take(_crashes);

    private static IReadOnlyList<string> Take(List<string> list)
    {
        if (list.Count == 0) return [];
        string[] taken = [.. list];
        list.Clear();
        return taken;
    }

    /// <summary>Drops what is left in the process file from an earlier editor (e.g. the computer was turned off).</summary>
    public void ForgetDead()
    {
        Load();
        _crashes.Clear();
    }

    /// <summary>True while a background build is still running.</summary>
    public bool IsBuilding => ReadPending() is { } pending && IsAlive(pending.Pid, "dotnet");

    /// <summary>
    /// Builds the servers and bots, then starts the zone servers and the account API. With <paramref name="wait"/>
    /// false the build runs in the background and <see cref="PollBuild"/> finishes the job. Returns a log message.
    /// </summary>
    public DevResult StartServer(bool wait)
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
        if (IsStopping) return "Sunucular kapanıyor, bitince tekrar dene.";
        if (!IsDatabasePortOpen())
            message += $"Uyarı: veritabanı (PostgreSQL, TCP {DatabasePort}) çalışmıyor görünüyor; API açılamayabilir.\n";

        message += StopStrayServers();
        var build = Build(wait, "Sunucular derleniyor (editör donmaz, bitince kendiliğinden başlar)...");
        return build with { Text = message + build.Text };
    }

    /// <summary>
    /// Starts <paramref name="count"/> load-test bots in one background process that logs to
    /// its own file (<see cref="BotsLogPath"/>). They get their tickets from the local account API. The bots are built together
    /// with the servers.
    /// </summary>
    public string StartBots(int count)
    {
        if (!AreServersUp()) return "Önce sunucuyu başlat.";
        if (IsBuilding) return "Bir derleme zaten sürüyor, bitince tekrar dene.";
        if (!File.Exists(_botsExe)) return "Yük botları derlenmemiş; sunucuyu yeniden başlat.";
        return LaunchBots(count);
    }

    /// <summary>Closes one player window, test player or process of load-test bots.</summary>
    public string StopPlayer(int pid)
    {
        var processes = Load();
        if (processes.Find(p => p.Pid == pid && p.IsPlayer) is not { } player) return "Bu oyuncu zaten kapanmış.";
        Kill(player);
        Save(processes.Where(p => p != player));
        return $"{player.Name} kapatıldı.";
    }

    /// <summary>Closes every player window, test player and load-test bot.</summary>
    public string StopPlayers()
    {
        var processes = Load();
        var players = processes.Where(p => p.IsPlayer).ToList();
        foreach (var player in players) Kill(player);
        Save(processes.Except(players));
        return players.Count == 0 ? "Kapatılacak oyuncu yok." : $"Kapatıldı: {string.Join(", ", players.Select(p => p.Name))}.";
    }

    /// <summary>If a background build has just finished, starts what it was for (or reports the errors).</summary>
    public DevResult? PollBuild()
    {
        if (ReadPending() is not { } pending || IsAlive(pending.Pid, "dotnet")) return null;
        File.Delete(_buildPendingFile);
        return FinishBuild(succeeded: null);
    }

    /// <summary>Starts <c>dotnet build</c> of the servers and bots.</summary>
    private DevResult Build(bool wait, string startedMessage)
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
        if (process is null) return DevResult.Failure("dotnet bulunamadı.");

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
    private DevResult FinishBuild(bool? succeeded)
    {
        var errors = File.Exists(_buildLogPath) ? File.ReadAllText(_buildLogPath).Trim() : "";
        var ok = succeeded ?? (errors.Length == 0 && File.Exists(_serverExe) && File.Exists(_apiExe));
        if (!ok) return DevResult.Failure("Sunucular derlenemedi:\n" + (errors.Length > 0 ? errors : "(hata kaydı yok)"));
        return LaunchApi() + "\n" + string.Join("\n", DevZone.All.Select(LaunchZone));
    }

    private string LaunchBots(int count)
    {
        var name = FreeName(BotsName, 1);
        var log = BotsLogPath(new DevProcess(BotsKind, 0, name));
        StartLog(log);
        var start = new ProcessStartInfo(_botsExe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(_botsExe)!,
        };
        foreach (var arg in new[] { "--count", count.ToString(), "--prefix", $"{name}_", "--log-file", log })
            start.ArgumentList.Add(arg);

        using var process = Process.Start(start);
        if (process is null) return "Yük botları başlatılamadı.";
        Save(Load().Append(new DevProcess(BotsKind, process.Id, name)));
        return $"{count} yük botu başlatıldı ({name}, saniyede 50 bağlanır). Sunucunun ölçümleri 10 sn'de bir Sunucular sekmesinde yenilenir.";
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
        StartLog(ApiLogPath);
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.ArgumentList.Add("--log-file");
        start.ArgumentList.Add(ApiLogPath);

        using var process = Process.Start(start);
        if (process is null) return "Hesap API'si başlatılamadı.";
        Save(Load().Append(new DevProcess(ApiKind, process.Id, ApiName)));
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
        StartLog(ZoneLogPath(zone));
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
        Save(Load().Append(new DevProcess(zone.Kind, process.Id, zone.Name)));
        return $"Oyun sunucusu {zone.Name} başlatıldı (PID {process.Id}, UDP {zone.Port}).";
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

    /// <summary>A server that is asked to stop, or was until a moment ago, is still being waited for.</summary>
    public bool IsStopping => File.Exists(_stopPendingFile);

    /// <summary>
    /// Asks the servers to stop without waiting for them; <see cref="PollStop"/> does the rest, and builds and starts
    /// them again if <paramref name="restart"/>.
    /// </summary>
    public string BeginStop(bool restart)
    {
        if (IsStopping) return "Sunucular zaten kapanıyor.";
        var processes = Load();
        if (!processes.Any(p => IsServer(p.Kind)))
            return IsAnyZonePortOpen() || IsApiPortOpen()
                ? "Bu panelin başlatmadığı bir sunucu çalışıyor; onu başlattığın yerden kapat."
                : "Sunucular zaten kapalı.";

        File.WriteAllText(_stopPendingFile, $"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + ZoneStopTimeoutMs} {(restart ? RestartWord : "stop")}");
        AskZonesToStop(processes);
        return "Sunucular kapatılıyor (pilotlar kaydediliyor)...";
    }

    /// <summary>
    /// Once the zone servers asked to stop are gone (or out of time) closes what is left, and restarts if that was
    /// asked for. Returns a message then, null while there is nothing to say.
    /// </summary>
    public DevResult? PollStop()
    {
        if (!IsStopping) return null;
        var (late, restart) = ReadStop();
        if (late < 0 && Load().Any(p => IsZoneKind(p.Kind))) return null;

        var message = StopServer();
        // A request left by an editor that was closed meanwhile only stops.
        if (!restart || late > StaleStopMs) return message;
        var started = StartServer(wait: false);
        return started with { Text = message + "\n" + started.Text };
    }

    /// <summary>How far past its deadline the stop is (negative before it), and whether a restart follows.</summary>
    private (long LateMs, bool Restart) ReadStop()
    {
        var parts = File.ReadAllText(_stopPendingFile).Split(' ', 2);
        var deadline = long.TryParse(parts[0], out var value) ? value : 0;
        return (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - deadline, parts.Length > 1 && parts[1] == RestartWord);
    }

    private void AskZonesToStop(IEnumerable<DevProcess> processes)
    {
        foreach (var zone in DevZone.All)
            if (processes.Any(p => p.Kind == zone.Kind))
                File.WriteAllText(Path.Combine(DevDir, zone.StopFile), "");
    }

    /// <summary>
    /// Stops the zone servers, the account API and the load-test bots that use them, waiting until they are gone. Also
    /// ends a stop begun by <see cref="BeginStop"/>.
    /// </summary>
    public string StopServer()
    {
        var stopping = IsStopping; // asked already, and maybe gone
        var timeoutMs = stopping ? (int)Math.Clamp(-ReadStop().LateMs, 0, ZoneStopTimeoutMs) : ZoneStopTimeoutMs;
        var entries = Load();
        File.Delete(_stopPendingFile);
        var servers = entries.Where(e => IsServer(e.Kind) || e.Kind == BotsKind).ToList();
        if (servers.Count == 0 && !stopping)
            return IsAnyZonePortOpen() || IsApiPortOpen()
                ? "Bu panelin başlatmadığı bir sunucu çalışıyor; onu başlattığın yerden kapat."
                : "Sunucular zaten kapalı.";

        // Ask every zone server to stop first, then wait: they save their players at the same time.
        var zones = servers.Where(e => IsZoneKind(e.Kind)).ToList();
        if (!stopping) AskZonesToStop(zones);
        var saved = true;
        foreach (var zone in zones) saved &= WaitForZoneServer(zone, timeoutMs);
        foreach (var other in servers.Where(e => !IsZoneKind(e.Kind))) Kill(other);
        Save(entries.Except(servers));
        return saved ? "Sunucular durduruldu." : "Sunucular durduruldu (oyun sunucusu zamanında kapanmadı, son ilerleme kaydedilmemiş olabilir).";
    }

    /// <summary>
    /// Waits a little for a zone server asked to shut down through its stop file (it saves every online pilot
    /// first). Kills it if it does not exit in time. Returns false in that case.
    /// </summary>
    private bool WaitForZoneServer(DevProcess server, int timeoutMs)
    {
        if (!IsAlive(server)) return true;
        try
        {
            using var process = Process.GetProcessById(server.Pid);
            if (process.WaitForExit(timeoutMs)) return true;
        }
        catch (ArgumentException)
        {
            return true; // already gone
        }
        Kill(server);
        return false;
    }

    /// <summary>
    /// Starts another game client. With <paramref name="autopilot"/> it has no window and hunts on its own; otherwise
    /// it is a window to play in. Its account is the first free one: Test1, Test2... or Pilot2, Pilot3...
    /// </summary>
    public string StartPlayer(bool autopilot)
    {
        var playerName = autopilot ? FreeName("Test", 1) : FreeName("Pilot", 2);
        var start = new ProcessStartInfo(_godotExe) { UseShellExecute = false, CreateNoWindow = autopilot };
        start.ArgumentList.Add("--path");
        start.ArgumentList.Add(ClientDir);
        if (autopilot) start.ArgumentList.Add("--headless");
        start.ArgumentList.Add("--");
        start.ArgumentList.Add($"--name={playerName}");
        start.ArgumentList.Add("--default-window"); // ignore the player's saved window size and full screen
        if (autopilot) start.ArgumentList.Add("--autopilot");

        using var process = Process.Start(start);
        if (process is null) return "İstemci başlatılamadı.";
        Save(Load().Append(new DevProcess(autopilot ? TestPlayerKind : WindowKind, process.Id, playerName)));
        return $"'{playerName}' başlatıldı ({(autopilot ? "penceresiz, otomatik pilot" : "pencereli")}).";
    }

    /// <summary>
    /// Opens the offline drone FPS benchmark in its own window (no server needed); it closes itself when done and
    /// writes its results to <see cref="BenchmarkLogPath"/>.
    /// </summary>
    public string StartBenchmark()
    {
        var start = new ProcessStartInfo(_godotExe) { UseShellExecute = false };
        StartLog(BenchmarkLogPath);
        foreach (var arg in new[] { "--path", ClientDir, "res://Core/Dev/DroneBenchmark/DroneBenchmark.tscn", "--", "--default-window", "--quit-when-done" })
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start);
        if (process is null) return "FPS testi başlatılamadı.";
        Save(Load().Append(new DevProcess(ToolKind, process.Id, "FPS testi")));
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
        Save(Load().Append(new DevProcess(ToolKind, process.Id, "Formasyon editörü")));
        return "Formasyon editörü açıldı. Değişiklikler hemen kaydedilir; açık oyun bir saniye içinde gösterir.";
    }

    public void StopAll()
    {
        StopServer();
        foreach (var entry in Load()) Kill(entry);
        Save([]);
    }

    private static bool IsServer(string kind) => IsZoneKind(kind) || kind == ApiKind;

    /// <summary>The first of prefix1, prefix2... that no running process has.</summary>
    private string FreeName(string prefix, int first)
    {
        var taken = Load().Select(p => p.Name).ToHashSet();
        var number = first;
        while (taken.Contains(prefix + number)) number++;
        return prefix + number;
    }

    /// <summary>Removes the log of an earlier run before its process starts a new one.</summary>
    private void StartLog(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // still held by someone; the new process replaces it
        }
        _startedLogs.Add(path);
    }

    /// <summary>
    /// Recorded processes that are still alive (a recycled pid with another program's name is dropped). A server that
    /// is gone without having been stopped is noted for <see cref="TakeCrashes"/>.
    /// </summary>
    private List<DevProcess> Load()
    {
        if (!File.Exists(_processFile)) return [];
        var alive = new List<DevProcess>();
        var dead = false;
        foreach (var line in File.ReadAllLines(_processFile))
        {
            var parts = line.Split(' ', 3);
            if (parts.Length < 2 || !int.TryParse(parts[1], out var pid)) continue;
            var process = new DevProcess(parts[0], pid, parts.Length > 2 ? parts[2] : parts[0]);
            if (StartOf(pid, ExpectedName(process)) is { } started)
            {
                alive.Add(process with { Started = started });
                continue;
            }
            dead = true;
            if (IsServer(process.Kind) && !IsStopping) _crashes.Add(process.Name);
        }
        if (dead) Save(alive);
        return alive;
    }

    private void Save(IEnumerable<DevProcess> processes)
    {
        Directory.CreateDirectory(DevDir);
        File.WriteAllLines(_processFile, processes.Select(p => $"{p.Kind} {p.Pid} {p.Name}"));
    }

    private string ExpectedName(DevProcess entry) => entry.Kind switch
    {
        _ when IsZoneKind(entry.Kind) => _serverProcessName,
        ApiKind => _apiProcessName,
        BotsKind => _botsProcessName,
        _ => _godotProcessName,
    };

    private bool IsAlive(DevProcess entry) => IsAlive(entry.Pid, ExpectedName(entry));

    private static bool IsAlive(int pid, string expectedName) => StartOf(pid, expectedName) is not null;

    /// <summary>When the process with this id started, or null if there is none or it is another program.</summary>
    private static DateTime? StartOf(int pid, string expectedName)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.HasExited || process.ProcessName != expectedName ? null : process.StartTime;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null; // no such process, or it exited meanwhile
        }
    }

    private void Kill(DevProcess entry)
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
