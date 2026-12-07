using System.Security.Cryptography;
using System.Text;
using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Realtime;

namespace Himmelbar.Api.Services;

/// <summary>
/// Validates the staff key (header X-Staff-Key), so only the staff app can call the staff endpoints.
/// This is the app-level gate; on top of it each staff member logs in and their role is checked by
/// StaffAuthorization ("Brugere og roller"). The key is configured in appsettings.json under Staff:ApiKey.
/// </summary>
public static class StaffKeyValidator
{
    public static bool IsValid(IConfiguration configuration, string? suppliedKey)
    {
        var expectedKey = configuration["Staff:ApiKey"];
        if (string.IsNullOrEmpty(expectedKey) || string.IsNullOrEmpty(suppliedKey))
        {
            return false;
        }

        // Constant-time comparison, so the response time does not reveal anything about the key.
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expectedKey),
            Encoding.UTF8.GetBytes(suppliedKey));
    }

    /// <summary>Adds the staff key check to all endpoints in a route group.</summary>
    public static RouteGroupBuilder RequireStaffKey(this RouteGroupBuilder group)
    {
        group.AddEndpointFilter(async (context, next) =>
        {
            var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
            var suppliedKey = context.HttpContext.Request.Headers[ApiHeaders.StaffKey].ToString();

            if (!IsValid(configuration, suppliedKey))
            {
                return Results.Json(new ErrorResponse("Kun personalet har adgang til denne funktion."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            return await next(context);
        });
        return group;
    }
}
