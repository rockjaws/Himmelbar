using Himmelbar.Shared.Dtos;

namespace Himmelbar.Api.Endpoints;

/// <summary>
/// Error responses with a Danish message the user interface can show directly.
/// </summary>
public static class ApiErrors
{
    public static IResult BadRequest(string message) =>
        Results.Json(new ErrorResponse(message), statusCode: StatusCodes.Status400BadRequest);

    public static IResult Unauthorized() =>
        Results.Json(new ErrorResponse("Du er ikke logget ind. Log ind og prøv igen."), statusCode: StatusCodes.Status401Unauthorized);

    public static IResult Forbidden(string message) =>
        Results.Json(new ErrorResponse(message), statusCode: StatusCodes.Status403Forbidden);

    public static IResult NotFound(string message) =>
        Results.Json(new ErrorResponse(message), statusCode: StatusCodes.Status404NotFound);

    public static IResult Conflict(string message) =>
        Results.Json(new ErrorResponse(message), statusCode: StatusCodes.Status409Conflict);
}
