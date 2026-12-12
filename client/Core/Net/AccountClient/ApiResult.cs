using SpaceMMO.Shared.Account;

namespace SpaceMMO.Client.Net;

/// <summary>Outcome of an account API call: the value, or the error and HTTP status (0 when there was no answer).</summary>
public readonly record struct ApiResult<T>(T? Value, ApiError? Error, int Status)
{
    public bool Ok => Error is null;
}
