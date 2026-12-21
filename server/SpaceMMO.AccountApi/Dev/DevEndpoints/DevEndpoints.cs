using System.Net;
using Microsoft.EntityFrameworkCore;
using SpaceMMO.Data;
using SpaceMMO.Shared.Account;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Validation;
using SpaceMMO.Shared.World;

namespace SpaceMMO.AccountApi;

/// <summary>
/// Development-only helpers, mapped only in the Development environment and answering only this computer.
/// Load-test bots get their tickets here in bulk, without passwords to hash, each with its map's zone server.
/// </summary>
public static class DevEndpoints
{
    private const int MaxBotsPerRequest = 500;

    public static void MapDevEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/dev/bot-tickets", BotTickets);
        app.MapHangarHistoryEndpoints();
    }

    private static async Task<IResult> BotTickets(BotTicketsRequest request, HttpContext http, SpaceMmoDbContext db,
        GameTokens tokens)
    {
        if (http.Connection.RemoteIpAddress is not { } remote || !IPAddress.IsLoopback(remote))
            return Results.NotFound();
        if (request.Count is < 1 or > MaxBotsPerRequest || request.FirstNumber < 0)
            return Results.BadRequest();

        var names = Enumerable.Range(request.FirstNumber, request.Count).Select(i => $"{request.Prefix}{i:D4}").ToList();
        if (!names.All(PlayerName.IsValid) || !names.All(AccountRules.IsValidUsername))
            return Results.BadRequest();

        var normalized = names.Select(AccountRules.Normalize).ToList();
        var existing = await db.Accounts.Include(a => a.Pilot)
            .Where(a => normalized.Contains(a.UsernameNormalized))
            .ToDictionaryAsync(a => a.UsernameNormalized);

        var now = DateTimeOffset.UtcNow;
        var accounts = new List<Account>(names.Count);
        for (var i = 0; i < names.Count; i++)
        {
            if (!existing.TryGetValue(normalized[i], out var account))
            {
                account = new Account
                {
                    Username = names[i],
                    UsernameNormalized = normalized[i],
                    PasswordHash = AuthEndpoints.NoPassword,
                    CreatedAt = now,
                };
                db.Accounts.Add(account);
            }
            account.Pilot ??= new Pilot
            {
                Name = names[i],
                NameNormalized = normalized[i],
                Faction = Factions.All[i % Factions.All.Count],
                MapId = MapCatalog.HomeOf(Factions.All[i % Factions.All.Count]),
                CreatedAt = now,
                UpdatedAt = now,
            };
            accounts.Add(account);
        }
        await db.SaveChangesAsync();

        var servers = await ZoneLookup.LiveServers(db);
        var tickets = accounts.Select(a =>
        {
            var pilot = a.Pilot!;
            var (host, port) = servers.GetValueOrDefault(MapCatalog.Resolve(pilot.MapId, pilot.Faction), ("", 0));
            return new BotTicket(tokens.CreateTicket(a.Id, pilot.Id, pilot.Name), host, port);
        }).ToList();
        return Results.Ok(new BotTicketsResponse(tickets));
    }
}
