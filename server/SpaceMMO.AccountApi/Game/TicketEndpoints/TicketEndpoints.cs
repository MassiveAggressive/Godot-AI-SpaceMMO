using Microsoft.EntityFrameworkCore;
using SpaceMMO.Data;
using SpaceMMO.Shared.Account;

namespace SpaceMMO.AccountApi;

/// <summary>
/// <c>POST /game/ticket</c>: a fresh game ticket for every connection to a zone server, and the address of the zone
/// server hosting the pilot's map (from the map directory).
/// </summary>
public static class TicketEndpoints
{
    public static void MapTicketEndpoints(this IEndpointRouteBuilder app) =>
        app.MapPost("/game/ticket", Issue).RequireAuthorization();

    private static async Task<IResult> Issue(HttpContext http, SpaceMmoDbContext db, GameTokens tokens)
    {
        var accountId = GameTokens.AccountId(http.User);
        var account = await db.Accounts.AsNoTracking().Include(a => a.Pilot).FirstOrDefaultAsync(a => a.Id == accountId);
        if (account is null || account.IsBanned) return Results.Unauthorized();
        if (account.Pilot is not { } pilot)
            return ApiResults.Error(404, ApiErrorCodes.NoPilot, "Önce bir pilot oluştur.");

        if (await ZoneLookup.ForPilot(db, pilot) is not var (host, port))
            return ApiResults.Error(503, ApiErrorCodes.MapOffline,
                "Bulunduğun haritanın sunucusu şu an kapalı. Birkaç saniye içinde yeniden denenecek.");

        var ticket = tokens.CreateTicket(account.Id, pilot.Id, pilot.Name);
        return Results.Ok(new TicketResponse(ticket, host, port));
    }
}
