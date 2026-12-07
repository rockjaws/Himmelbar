using System.Net;

namespace Himmelbar.Shared.Http;

/// <summary>
/// Result of a call from one of the user interfaces to the API: either a value or a Danish error
/// message that can be shown directly. Pages never have to catch exceptions from the API themselves.
/// </summary>
public sealed record ApiResult<T>(T? Value, string? ErrorMessage, HttpStatusCode? StatusCode)
{
    public bool IsSuccess => ErrorMessage is null;

    public static ApiResult<T> Success(T value) => new(value, null, null);

    public static ApiResult<T> Failure(string message, HttpStatusCode? statusCode = null) => new(default, message, statusCode);
}
