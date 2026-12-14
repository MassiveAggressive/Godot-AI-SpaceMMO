namespace SpaceMMO.Shared.Account;

/// <summary>
/// Answer to <see cref="SellUnlockRequest"/>: a short-lived token the client hands to its zone server
/// (<c>UnlockSellingPacket</c>), which then lets the pilot sell for the rest of the session.
/// </summary>
public sealed record SellUnlockResponse(string Token);
