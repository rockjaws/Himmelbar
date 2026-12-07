using Himmelbar.Api.Endpoints;
using Himmelbar.Logic.Models;

namespace Himmelbar.Api.Services;

/// <summary>
/// Role-based access for the staff endpoints (Should Have "Brugere og roller"). The filter finds the
/// logged-in staff member from the token and checks the permission from the Staff domain class
/// (e.g. Staff.CanManageMenu), so the rules for each role live in one place.
/// </summary>
public static class StaffAuthorization
{
    private const string StaffItemKey = "Himmelbar.CurrentStaff";

    /// <summary>
    /// Requires a logged-in staff member on every endpoint in the group, optionally with a permission.
    /// Answers 401 without a valid login and 403 when the role does not allow the action.
    /// </summary>
    public static RouteGroupBuilder RequireStaff(this RouteGroupBuilder group, Func<Staff, bool>? permission = null)
    {
        group.AddEndpointFilter(async (context, next) =>
        {
            var tokens = context.HttpContext.RequestServices.GetRequiredService<StaffTokenService>();
            var staff = tokens.GetStaff(context.HttpContext);

            if (staff is null)
            {
                return ApiErrors.Unauthorized();
            }

            if (permission is not null && !permission(staff))
            {
                return ApiErrors.Forbidden("Din rolle giver ikke adgang til denne funktion.");
            }

            context.HttpContext.Items[StaffItemKey] = staff;
            return await next(context);
        });
        return group;
    }

    /// <summary>The staff member found by <see cref="RequireStaff"/> for the current request.</summary>
    public static Staff CurrentStaff(this HttpContext httpContext) =>
        httpContext.Items[StaffItemKey] as Staff
        ?? throw new InvalidOperationException("Endpointet kræver RequireStaff().");
}
