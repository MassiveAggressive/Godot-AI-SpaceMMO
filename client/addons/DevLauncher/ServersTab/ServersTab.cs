#if TOOLS
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>The servers in a table: whether they run, since when, and the zone servers' players, tick, CPU and memory.</summary>
[Tool]
public partial class ServersTab : VBoxContainer
{
    private const string DatabaseKind = "database";
    private const int State = 1, Age = 2, Players = 3, Tick = 4, Cpu = 5, Memory = 6, About = 7;

    private Tree? _table;
    private readonly Dictionary<string, ZoneStats> _stats = [];

    private Tree Table => DevUi.Get(this, ref _table, "ServerTable");

    public static ServersTab Create()
    {
        var tab = new ServersTab { Name = "Sunucular" };
        var table = DevUi.Table("ServerTable", ("Sunucu", 130), ("Durum", 160), ("Açık", 100), ("Oyuncu", 80),
            ("Adım süresi (ort. / en uzun)", 210), ("İşlemci", 80), ("Bellek", 80), ("Açıklama", 100));
        tab.AddChild(table);
        foreach (var zone in DevZone.All) AddRow(table, zone.Kind, zone.Name, $"Haritalar: {zone.MapNames}");
        AddRow(table, DevProcesses.ApiKind, "Hesap API", "Kayıt, giriş ve oyun biletleri.");
        AddRow(table, DatabaseKind, "Veritabanı", "PostgreSQL; Windows ile birlikte açılır.");
        return tab;
    }

    private static void AddRow(Tree table, string kind, string name, string about)
    {
        var row = table.CreateItem();
        row.SetMetadata(0, kind);
        row.SetText(0, name);
        row.SetText(About, about);
        row.SetCustomColor(About, DevUi.Dim);
    }

    /// <summary>Takes a zone server's latest report from what it just logged.</summary>
    public void ReadStats(string kind, string log)
    {
        if (ZoneStats.LastIn(log) is { } stats) _stats[kind] = stats;
    }

    public void ShowState(DevSnapshot now)
    {
        foreach (var row in Table.GetRoot().GetChildren())
        {
            var kind = row.GetMetadata(0).AsString();
            if (kind == DatabaseKind)
                Set(row, State, now.DatabaseOpen ? "çalışıyor" : "KAPALI", now.DatabaseOpen ? DevUi.Good : DevUi.Bad);
            else if (now.Servers.FirstOrDefault(server => server.Kind == kind) is { } server)
                ShowServer(row, server, now);
        }
    }

    private void ShowServer(TreeItem row, DevServer server, DevSnapshot now)
    {
        var (state, color) = server switch
        {
            _ when now.Stopping => ("kapanıyor...", DevUi.Busy),
            { Open: true, Own: null } => ("çalışıyor (dışarıdan)", DevUi.Good),
            { Open: true } => ("çalışıyor", DevUi.Good),
            { Own: not null } => ("açılıyor...", DevUi.Busy),
            _ when now.Building => ("derleniyor...", DevUi.Busy),
            _ when now.HasOwnServer => ("KAPANDI", DevUi.Bad),
            _ => ("kapalı", DevUi.Dim),
        };
        Set(row, State, state, color);
        row.SetText(Age, server.Own is { } own ? DevUi.Since(own.Started) : "");
        if (server.Kind == DevProcesses.ApiKind) return;

        var stats = server.Open && _stats.TryGetValue(server.Kind, out var last) && last.IsCurrent ? last : null;
        row.SetText(Players, stats?.Online ?? (server.Open ? "0" : ""));
        row.SetText(Tick, stats is null ? "" : $"{stats.TickAverage} / {stats.TickMax} ms");
        row.SetText(Cpu, stats is null ? "" : $"%{stats.Cpu}");
        row.SetText(Memory, stats is null ? "" : $"{stats.Memory} MB");
    }

    private static void Set(TreeItem row, int column, string text, Color color)
    {
        if (row.GetText(column) == text) return;
        row.SetText(column, text);
        row.SetCustomColor(column, color);
    }
}
#endif
