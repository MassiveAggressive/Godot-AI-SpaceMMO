using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SpaceMMO.Data;
using SpaceMMO.Shared.Account;

namespace SpaceMMO.AccountApi;

/// <summary>
/// <c>/auth/register</c>, <c>/auth/login</c> and <c>/auth/resume</c> (logging in again with a remember token from an
/// earlier login, see <see cref="GameTokens.CreateRemember"/>).
/// </summary>
public static class AuthEndpoints
{
    /// <summary>Marks accounts that cannot log in with a password (load-test bots).</summary>
    public const string NoPassword = "!";

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/auth").RequireRateLimiting(Program.AuthRateLimit);
        auth.MapPost("/register", Register);
        auth.MapPost("/login", Login);
        auth.MapPost("/resume", Resume);
    }

    private static async Task<IResult> Register(RegisterRequest request, SpaceMmoDbContext db,
        IPasswordHasher<Account> hasher, ILogger<Program> log)
    {
        var username = request.Username?.Trim() ?? "";
        if (!AccountRules.IsValidUsername(username))
            return ApiResults.Error(400, ApiErrorCodes.InvalidUsername,
                $"Kullanıcı adı {AccountRules.MinUsernameLength}-{AccountRules.MaxUsernameLength} karakter olmalı: harf, rakam, '_' veya '-'.");
        if (!AccountRules.IsValidPassword(request.Password))
            return ApiResults.Error(400, ApiErrorCodes.InvalidPassword,
                $"Şifre en az {AccountRules.MinPasswordLength} karakter olmalı.");

        var normalized = AccountRules.Normalize(username);
        if (await db.Accounts.AnyAsync(a => a.UsernameNormalized == normalized))
            return UsernameTaken();

        var account = new Account
        {
            Username = username,
            UsernameNormalized = normalized,
            PasswordHash = "",
            CreatedAt = DateTimeOffset.UtcNow,
        };
        account.PasswordHash = hasher.HashPassword(account, request.Password);
        db.Accounts.Add(account);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return UsernameTaken(); // registered by someone else a moment ago
        }

        log.LogInformation("Account '{Username}' registered (id {Id}).", username, account.Id);
        return Results.Created();
    }

    private static async Task<IResult> Login(LoginRequest request, SpaceMmoDbContext db,
        IPasswordHasher<Account> hasher, GameTokens tokens, ILogger<Program> log)
    {
        var normalized = AccountRules.Normalize(request.Username ?? "");
        var account = await db.Accounts.Include(a => a.Pilot).FirstOrDefaultAsync(a => a.UsernameNormalized == normalized);

        if (account is null || account.PasswordHash == NoPassword)
        {
            // Spend the same time as a real check, so response times do not reveal which usernames exist.
            hasher.VerifyHashedPassword(DummyAccount, DummyHash, request.Password ?? "");
            return InvalidCredentials();
        }

        var check = hasher.VerifyHashedPassword(account, account.PasswordHash, request.Password ?? "");
        if (check == PasswordVerificationResult.Failed)
            return InvalidCredentials();
        if (check == PasswordVerificationResult.SuccessRehashNeeded)
            account.PasswordHash = hasher.HashPassword(account, request.Password!);
        if (account.IsBanned)
            return ApiResults.Error(403, ApiErrorCodes.Banned, "Bu hesap kapatılmış.");

        log.LogInformation("Account '{Username}' logged in{Remember}.", account.Username,
            request.Remember ? " (remembered on the device)" : "");
        return await LoggedIn(account, request.Remember, db, tokens);
    }

    private static async Task<IResult> Resume(ResumeRequest request, SpaceMmoDbContext db, GameTokens tokens,
        ILogger<Program> log)
    {
        if (tokens.ValidateRemember(request.RememberToken ?? "") is not { } remembered)
            return RememberInvalid();
        var (accountId, stamp) = remembered;
        var account = await db.Accounts.Include(a => a.Pilot).FirstOrDefaultAsync(a => a.Id == accountId);
        if (account is null || account.PasswordHash == NoPassword
            || GameTokens.RememberStamp(account.PasswordHash) != stamp)
            return RememberInvalid();
        if (account.IsBanned)
            return ApiResults.Error(403, ApiErrorCodes.Banned, "Bu hesap kapatılmış.");

        log.LogInformation("Account '{Username}' logged in with a remember token.", account.Username);
        return await LoggedIn(account, remember: true, db, tokens);
    }

    /// <summary>A session token, and with <paramref name="remember"/> a fresh remember token.</summary>
    private static async Task<IResult> LoggedIn(Account account, bool remember, SpaceMmoDbContext db, GameTokens tokens)
    {
        account.LastLoginAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();

        var (token, expires) = tokens.CreateSession(account.Id);
        var rememberToken = remember ? tokens.CreateRemember(account.Id, GameTokens.RememberStamp(account.PasswordHash)) : null;
        return Results.Ok(new LoginResponse(token, expires, PilotEndpoints.ToInfo(account.Pilot), rememberToken,
            account.Username));
    }

    private static readonly Account DummyAccount = new() { Username = "", UsernameNormalized = "", PasswordHash = "" };
    private static readonly string DummyHash = new PasswordHasher<Account>().HashPassword(DummyAccount, "not-a-real-password");

    private static IResult UsernameTaken() =>
        ApiResults.Error(409, ApiErrorCodes.UsernameTaken, "Bu kullanıcı adı alınmış.");

    private static IResult RememberInvalid() =>
        ApiResults.Error(401, ApiErrorCodes.RememberInvalid, "Kayıtlı girişin süresi doldu; şifrenle giriş yap.");

    private static IResult InvalidCredentials() =>
        ApiResults.Error(401, ApiErrorCodes.InvalidCredentials, "Kullanıcı adı veya şifre yanlış.");
}
