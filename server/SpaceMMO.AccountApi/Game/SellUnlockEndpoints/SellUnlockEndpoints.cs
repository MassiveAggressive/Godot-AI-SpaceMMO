using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SpaceMMO.Data;
using SpaceMMO.Shared.Account;

namespace SpaceMMO.AccountApi;

/// <summary>
/// <c>POST /game/sell-unlock</c>: checks the logged-in account's password and returns a sell unlock token
/// (<see cref="GameTokens.CreateSellUnlock"/>) for the zone server. Selling items and drones needs it once per session.
/// </summary>
public static class SellUnlockEndpoints
{
    public static void MapSellUnlockEndpoints(this IEndpointRouteBuilder app) =>
        app.MapPost("/game/sell-unlock", Unlock).RequireAuthorization();

    private static async Task<IResult> Unlock(SellUnlockRequest request, HttpContext http, SpaceMmoDbContext db,
        IPasswordHasher<Account> hasher, GameTokens tokens, ILogger<Program> log)
    {
        var accountId = GameTokens.AccountId(http.User);
        var account = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId);
        if (account is null || account.IsBanned) return Results.Unauthorized();
        if (hasher.VerifyHashedPassword(account, account.PasswordHash, request.Password ?? "")
            == PasswordVerificationResult.Failed)
        {
            log.LogInformation("Account '{Username}' gave a wrong password to unlock selling.", account.Username);
            return ApiResults.Error(401, ApiErrorCodes.InvalidCredentials, "Şifre yanlış.");
        }
        return Results.Ok(new SellUnlockResponse(tokens.CreateSellUnlock(account.Id)));
    }
}
