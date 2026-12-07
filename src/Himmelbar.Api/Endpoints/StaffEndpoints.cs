using Himmelbar.Api.Services;
using Himmelbar.Logic.Interfaces;
using Himmelbar.Logic.Models;
using Himmelbar.Logic.Services;
using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Enums;

namespace Himmelbar.Api.Endpoints;

/// <summary>
/// Endpoints for staff login and staff management (Should Have "Brugere og roller").
/// Staff log in like guests: mobile number → temporary code → login. Every endpoint also requires the
/// staff app's key, so guests cannot even reach the staff login.
/// </summary>
public static class StaffEndpoints
{
    public static void MapStaffEndpoints(this IEndpointRouteBuilder app)
    {
        var login = app.MapGroup("/api/staff").WithTags("Personale").RequireStaffKey();
        login.MapPost("/login-code", RequestLoginCode);
        login.MapPost("/login", Login);

        var me = app.MapGroup("/api/staff").WithTags("Personale").RequireStaffKey().RequireStaff();
        me.MapGet("/me", (HttpContext httpContext) => Results.Ok(httpContext.CurrentStaff().ToDto()));

        // Only the owner may see and change staff and roles.
        var manage = app.MapGroup("/api/staff").WithTags("Personale").RequireStaffKey().RequireStaff(staff => staff.CanManageStaff());
        manage.MapGet("/", GetAllStaff);
        manage.MapPost("/", CreateStaff);
        manage.MapPut("/{staffId:int}/role", UpdateRole);
        manage.MapDelete("/{staffId:int}", DeleteStaff);
    }

    private static IResult RequestLoginCode(RequestLoginCodeRequest request, IUserRepository userRepository,
        LoginCodeService loginCodes, IConfiguration configuration)
    {
        if (!Guest.IsValidPhoneNumber(request.PhoneNumber))
        {
            return ApiErrors.BadRequest("Indtast et gyldigt dansk mobilnummer på 8 cifre.");
        }

        if (userRepository.GetStaffByPhone(request.PhoneNumber) is null)
        {
            return ApiErrors.NotFound("Der findes ingen medarbejder med dette mobilnummer. Kontakt ejeren.");
        }

        var code = loginCodes.SendCode(request.PhoneNumber);
        var showCode = configuration.GetValue("LoginCode:ShowCodeOnScreen", true);
        return Results.Ok(new LoginCodeResponse(showCode ? code : null));
    }

    private static IResult Login(LoginRequest request, IUserRepository userRepository, LoginCodeService loginCodes,
        StaffTokenService staffTokens)
    {
        if (!loginCodes.VerifyCode(request.PhoneNumber, request.Code))
        {
            return ApiErrors.BadRequest("Koden er forkert eller udløbet. Bed om en ny kode.");
        }

        var staff = userRepository.GetStaffByPhone(request.PhoneNumber);
        if (staff is null)
        {
            return ApiErrors.NotFound("Der findes ingen medarbejder med dette mobilnummer. Kontakt ejeren.");
        }

        return Results.Ok(new StaffAuthResponse(staffTokens.CreateToken(staff), staff.ToDto()));
    }

    private static IResult GetAllStaff(IUserRepository userRepository) =>
        Results.Ok(userRepository.GetAllStaff().Select(staff => staff.ToDto()).ToList());

    private static IResult CreateStaff(CreateStaffRequest request, IUserRepository userRepository)
    {
        if (!Staff.IsValidName(request.Name))
        {
            return ApiErrors.BadRequest($"Indtast et navn (højst {Guest.MaxNameLength} tegn).");
        }

        if (!Guest.IsValidPhoneNumber(request.PhoneNumber))
        {
            return ApiErrors.BadRequest("Indtast et gyldigt dansk mobilnummer på 8 cifre.");
        }

        if (!Enum.IsDefined(request.Role))
        {
            return ApiErrors.BadRequest("Ukendt rolle.");
        }

        var staff = new Staff { Name = request.Name.Trim(), PhoneNumber = request.PhoneNumber, Role = request.Role };
        if (!userRepository.SaveStaff(staff))
        {
            return ApiErrors.Conflict("Der findes allerede en medarbejder med dette mobilnummer.");
        }

        return Results.Created($"/api/staff/{staff.Id}", staff.ToDto());
    }

    private static IResult UpdateRole(int staffId, UpdateStaffRoleRequest request, IUserRepository userRepository)
    {
        if (!Enum.IsDefined(request.Role))
        {
            return ApiErrors.BadRequest("Ukendt rolle.");
        }

        var staff = userRepository.GetStaffById(staffId);
        if (staff is null)
        {
            return ApiErrors.NotFound("Medarbejderen findes ikke.");
        }

        // Somebody must always be able to manage the menu and the staff.
        if (staff.Role == StaffRole.Owner && request.Role != StaffRole.Owner && IsLastOwner(userRepository))
        {
            return ApiErrors.Conflict("Der skal altid være mindst én ejer.");
        }

        userRepository.UpdateStaffRole(staffId, request.Role);
        staff.Role = request.Role;
        return Results.Ok(staff.ToDto());
    }

    private static IResult DeleteStaff(int staffId, HttpContext httpContext, IUserRepository userRepository)
    {
        if (httpContext.CurrentStaff().Id == staffId)
        {
            return ApiErrors.Conflict("Du kan ikke slette dig selv.");
        }

        var staff = userRepository.GetStaffById(staffId);
        if (staff is null)
        {
            return ApiErrors.NotFound("Medarbejderen findes ikke.");
        }

        if (staff.Role == StaffRole.Owner && IsLastOwner(userRepository))
        {
            return ApiErrors.Conflict("Der skal altid være mindst én ejer.");
        }

        userRepository.DeleteStaff(staffId);
        return Results.NoContent();
    }

    private static bool IsLastOwner(IUserRepository userRepository) =>
        userRepository.GetAllStaff().Count(staff => staff.Role == StaffRole.Owner) <= 1;
}
