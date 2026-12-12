using SpaceMMO.Shared.Account;

namespace SpaceMMO.AccountApi;

/// <summary>Failed calls always answer with an <see cref="ApiError"/> body.</summary>
public static class ApiResults
{
    public static IResult Error(int status, string code, string message) =>
        Results.Json(new ApiError(code, message), statusCode: status);
}
