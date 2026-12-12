using Microsoft.EntityFrameworkCore;
using Npgsql;
using SpaceMMO.Data;
using SpaceMMO.Shared.Account;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Validation;
using SpaceMMO.Shared.World;

namespace SpaceMMO.AccountApi;

/// <summary><c>GET /pilot</c> and <c>POST /pilot</c> (one pilot per account). Need a session token.</summary>
public static class PilotEndpoints
{
    public static void MapPilotEndpoints(this IEndpointRouteBuilder app)
    {
        var pilot = app.MapGroup("/pilot").RequireAuthorization();
        pilot.MapGet("/", Get);
        pilot.MapPost("/", Create);
    }

    public static PilotInfo? ToInfo(Pilot? pilot) =>
        pilot is null ? null : new PilotInfo(pilot.Name, pilot.Faction, pilot.Xp, pilot.Credits);

    private static async Task<IResult> Get(HttpContext http, SpaceMmoDbContext db)
    {
        var accountId = GameTokens.AccountId(http.User);
        var pilot = await db.Pilots.AsNoTracking().FirstOrDefaultAsync(p => p.AccountId == accountId);
        return pilot is null
            ? ApiResults.Error(404, ApiErrorCodes.NoPilot, "Bu hesabın henüz pilotu yok.")
            : Results.Ok(ToInfo(pilot));
    }

    private static async Task<IResult> Create(CreatePilotRequest request, HttpContext http, SpaceMmoDbContext db,
        ILogger<Program> log)
    {
        if (GameTokens.AccountId(http.User) is not { } accountId) return Results.Unauthorized();

        var name = request.Name?.Trim() ?? "";
        if (!PlayerName.IsValid(name))
            return ApiResults.Error(400, ApiErrorCodes.InvalidPilotName,
                "Pilot adı 3-16 karakter olmalı: harf, rakam, '_' veya '-'.");
        if (!Factions.IsValid(request.Faction))
            return ApiResults.Error(400, ApiErrorCodes.InvalidFaction, "Geçersiz fraksiyon.");

        if (await db.Pilots.AnyAsync(p => p.AccountId == accountId))
            return ApiResults.Error(409, ApiErrorCodes.PilotExists, "Bu hesabın zaten bir pilotu var.");

        var now = DateTimeOffset.UtcNow;
        var pilot = new Pilot
        {
            AccountId = accountId,
            Name = name,
            NameNormalized = AccountRules.Normalize(name),
            Faction = request.Faction,
            MapId = MapCatalog.HomeOf(request.Faction),
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Pilots.Add(pilot);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } unique)
        {
            return unique.ConstraintName?.Contains("name") == true
                ? ApiResults.Error(409, ApiErrorCodes.PilotNameTaken, "Bu pilot adı alınmış.")
                : ApiResults.Error(409, ApiErrorCodes.PilotExists, "Bu hesabın zaten bir pilotu var.");
        }

        log.LogInformation("Pilot '{Name}' created ({Faction}) for account {AccountId}.", name, request.Faction, accountId);
        return Results.Ok(ToInfo(pilot));
    }
}
