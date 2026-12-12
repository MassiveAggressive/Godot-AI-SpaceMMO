namespace SpaceMMO.Shared.Account;

/// <summary>
/// <c>POST /dev/bot-tickets</c>, development only: game tickets for load-test bots named
/// <c>{Prefix}{FirstNumber:D4}</c> onward. Their accounts and pilots are created on first use and have no password.
/// </summary>
public sealed record BotTicketsRequest(string Prefix, int FirstNumber, int Count);
