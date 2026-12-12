namespace SpaceMMO.Shared.Account;

/// <summary>Body of every failed API call. <see cref="Code"/> is stable (see <see cref="ApiErrorCodes"/>).</summary>
public sealed record ApiError(string Code, string Message);
