using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SpaceMMO.Data;
using SpaceMMO.Shared.Account;
using SpaceMMO.Shared.Economy;

namespace SpaceMMO.AccountApi;

/// <summary>
/// Development-only: lists a pilot's hangar copies (<see cref="HangarHistory"/>) and puts one back. Answers in plain
/// Turkish text for the editor panel. A pilot in the game is never restored (its server would save over it); the
/// hangar being replaced is copied to the history first, so a restore can be undone.
/// </summary>
public static class HangarHistoryEndpoints
{
    private const string ServerId = "api";

    public static void MapHangarHistoryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/dev/hangar-history", List);
        app.MapPost("/dev/hangar-restore", Restore);
    }

    private static async Task<IResult> List(string pilot, HttpContext http, SpaceMmoDbContext db)
    {
        if (!IsLocal(http)) return Results.NotFound();
        if (await Find(db, pilot) is not { } found) return Results.Text($"\"{pilot}\" adlı pilot yok.");

        var copies = await db.HangarHistory.AsNoTracking().Where(h => h.PilotId == found.Id)
            .OrderByDescending(h => h.CreatedAt).ThenByDescending(h => h.Id).ToListAsync();
        var text = new StringBuilder();
        text.AppendLine($"{found.Name}: {copies.Count} kopya (en yenisi üstte). Geri yüklemek için kopyanın numarasını yaz.");
        text.AppendLine($"  şimdiki     {Summary(found.Hangar, found.Credits)}");
        foreach (var copy in copies)
            text.AppendLine($"  #{copy.Id,-8}  {copy.CreatedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss}  {ReasonName(copy.Reason),-14} " +
                            $"{copy.ServerId,-10} {Summary(copy.Hangar, copy.Credits)}");
        return Results.Text(text.ToString());
    }

    private static async Task<IResult> Restore(string pilot, long id, HttpContext http, SpaceMmoDbContext db)
    {
        if (!IsLocal(http)) return Results.NotFound();
        if (await Find(db, pilot) is not { } found) return Results.Text($"\"{pilot}\" adlı pilot yok.");

        var liveSince = DateTimeOffset.UtcNow - MapServer.LiveWindow;
        if (await db.OnlinePilots.AnyAsync(o => o.PilotId == found.Id && o.HeartbeatAt > liveSince))
            return Results.Text($"{found.Name} şu an oyunda. Önce oyundan çıkmalı; yoksa sunucusu geri yüklenen kaydın üstüne yazar.");
        var copy = await db.HangarHistory.AsNoTracking().FirstOrDefaultAsync(h => h.Id == id && h.PilotId == found.Id);
        if (copy is null) return Results.Text($"{found.Name} için #{id} numaralı kopya yok.");
        if (copy.SchemaVersion < HangarState.OldestKeptVersion)
            return Results.Text($"#{id} eski kayıt biçiminde (s{copy.SchemaVersion}); sistem baştan başladığı için geri yüklenemez, yalnızca bakılabilir.");

        await using var transaction = await db.Database.BeginTransactionAsync();
        var now = DateTimeOffset.UtcNow;
        if (found.Hangar is { } current)
            db.HangarHistory.Add(new HangarHistory
            {
                PilotId = found.Id,
                CreatedAt = now,
                Reason = HangarHistoryReasons.Restore,
                SchemaVersion = VersionOf(current),
                ServerId = ServerId,
                Credits = found.Credits,
                Hangar = current,
            });
        await db.SaveChangesAsync();
        await db.Pilots.Where(p => p.Id == found.Id).ExecuteUpdateAsync(set => set
            .SetProperty(p => p.Hangar, copy.Hangar)
            .SetProperty(p => p.Credits, copy.Credits)
            .SetProperty(p => p.UpdatedAt, now));
        HangarHistoryRules.Prune(db, [found.Id]);
        await transaction.CommitAsync();
        return Results.Text($"{found.Name}: #{id} ({copy.CreatedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss}) geri yüklendi. " +
                            "Önceki hâli \"geri yükleme öncesi\" diye geçmişte duruyor.");
    }

    private sealed record FoundPilot(long Id, string Name, string? Hangar, long Credits);

    private static async Task<FoundPilot?> Find(SpaceMmoDbContext db, string name)
    {
        var normalized = AccountRules.Normalize(name ?? "");
        return await db.Pilots.AsNoTracking().Where(p => p.NameNormalized == normalized)
            .Select(p => new FoundPilot(p.Id, p.Name, p.Hangar, p.Credits)).FirstOrDefaultAsync();
    }

    private static bool IsLocal(HttpContext http) =>
        http.Connection.RemoteIpAddress is { } remote && IPAddress.IsLoopback(remote);

    private static string ReasonName(string reason) => reason switch
    {
        HangarHistoryReasons.Save => "kayıt öncesi",
        HangarHistoryReasons.LoadLoss => "yükleme kaybı",
        HangarHistoryReasons.Restore => "geri yükleme öncesi",
        HangarHistoryReasons.Reset => "baştan başlama öncesi",
        _ => reason,
    };

    /// <summary>A line about a saved hangar: its format, how many ships, items, drones and pets, credits and size.</summary>
    private static string Summary(string? hangar, long credits)
    {
        if (string.IsNullOrEmpty(hangar)) return "boş (henüz oyuna girmemiş)";
        try
        {
            using var document = JsonDocument.Parse(hangar);
            var root = document.RootElement;
            int Count(string name) =>
                root.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array ? list.GetArrayLength() : 0;
            var pets = Count("Pets") + (root.TryGetProperty("Pet", out var p) && p.ValueKind == JsonValueKind.Object ? 1 : 0); // one, before format 16
            return $"s{VersionOf(hangar)}  {Count("Ships")} gemi, {Count("Items")} eşya, {Count("Drones")} dron, {pets} pet, " +
                   $"{credits:N0} kredi, {Encoding.UTF8.GetByteCount(hangar) / 1024.0:0.0} KB";
        }
        catch (JsonException)
        {
            return "okunamıyor";
        }
    }

    private static int VersionOf(string hangar)
    {
        try
        {
            using var document = JsonDocument.Parse(hangar);
            return document.RootElement.TryGetProperty("SchemaVersion", out var version) && version.TryGetInt32(out var value)
                ? value
                : 0;
        }
        catch (JsonException)
        {
            return 0;
        }
    }
}
