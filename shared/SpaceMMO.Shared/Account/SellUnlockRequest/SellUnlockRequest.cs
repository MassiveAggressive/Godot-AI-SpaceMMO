namespace SpaceMMO.Shared.Account;

/// <summary><c>POST /game/sell-unlock</c> (with the session token): the account's password, to unlock selling.</summary>
public sealed record SellUnlockRequest(string Password);
