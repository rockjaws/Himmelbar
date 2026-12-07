using Himmelbar.Api.Services;
using Himmelbar.Logic.Interfaces;
using Himmelbar.Logic.Models;
using Himmelbar.Logic.Services;
using Himmelbar.Shared.Dtos;

namespace Himmelbar.Api.Endpoints;

/// <summary>
/// Endpoints for the guest profile: login code, profile creation (sequence diagram 1), login,
/// order history and profile deletion (GDPR).
/// </summary>
public static class GuestEndpoints
{
    public static void MapGuestEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/guests").WithTags("Gæster");

        group.MapPost("/login-code", RequestLoginCode);
        group.MapPost("/", CreateProfile);
        group.MapPost("/login", Login);
        group.MapGet("/me", GetCurrentGuest);
        group.MapDelete("/me", DeleteProfile);
        group.MapGet("/me/orders", GetOrderHistory);
        group.MapGet("/me/orders/{orderId:int}", GetOrder);
    }

    /// <summary>Wireframe "Send kode": sends a temporary code to the mobile number.</summary>
    private static IResult RequestLoginCode(RequestLoginCodeRequest request, LoginCodeService loginCodes, IConfiguration configuration)
    {
        if (!Guest.IsValidPhoneNumber(request.PhoneNumber))
        {
            return ApiErrors.BadRequest("Indtast et gyldigt dansk mobilnummer på 8 cifre.");
        }

        var code = loginCodes.SendCode(request.PhoneNumber);

        // SMS sending is simulated, so the code can be shown on screen (see LoginCode:ShowCodeOnScreen).
        var showCode = configuration.GetValue("LoginCode:ShowCodeOnScreen", true);
        return Results.Ok(new LoginCodeResponse(showCode ? code : null));
    }

    /// <summary>
    /// Wireframe "Opret": creates the profile after the 18+ confirmation and the SMS code
    /// (sequence diagram 1: createProfile(name, phoneNumber)).
    /// </summary>
    private static IResult CreateProfile(
        CreateProfileRequest request,
        LoginCodeService loginCodes,
        IUserRepository userRepository,
        IOrderRepository orderRepository,
        GuestTokenService guestTokens)
    {
        if (!Guest.IsValidName(request.Name))
        {
            return ApiErrors.BadRequest($"Indtast dit navn (højst {Guest.MaxNameLength} tegn).");
        }

        if (!Guest.IsValidPhoneNumber(request.PhoneNumber))
        {
            return ApiErrors.BadRequest("Indtast et gyldigt dansk mobilnummer på 8 cifre.");
        }

        // The UI already blocks a "No" (sequence diagram 1, alt branch). Checked again in case the API is called directly.
        if (!request.IsOver18)
        {
            return ApiErrors.Forbidden("Du skal være fyldt 18 år for at oprette en profil.");
        }

        if (!loginCodes.VerifyCode(request.PhoneNumber, request.Code))
        {
            return ApiErrors.BadRequest("Koden er forkert eller udløbet. Bed om en ny kode.");
        }

        var guest = new Guest(userRepository, orderRepository);
        guest.VerifyAge(request.IsOver18);

        if (!guest.CreateProfile(request.Name, request.PhoneNumber))
        {
            return ApiErrors.Conflict("Mobilnummeret er allerede registreret. Log ind i stedet.");
        }

        return Results.Created("/api/guests/me", new AuthResponse(guestTokens.CreateToken(guest), guest.ToDto()));
    }

    /// <summary>Login for an existing guest with mobile number and code.</summary>
    private static IResult Login(LoginRequest request, LoginCodeService loginCodes, IUserRepository userRepository, GuestTokenService guestTokens)
    {
        if (!Guest.IsValidPhoneNumber(request.PhoneNumber))
        {
            return ApiErrors.BadRequest("Indtast et gyldigt dansk mobilnummer på 8 cifre.");
        }

        if (!loginCodes.VerifyCode(request.PhoneNumber, request.Code))
        {
            return ApiErrors.BadRequest("Koden er forkert eller udløbet. Bed om en ny kode.");
        }

        var guest = userRepository.GetGuestByPhone(request.PhoneNumber);
        if (guest is null)
        {
            return ApiErrors.NotFound("Der findes ingen profil med dette mobilnummer. Opret en profil i stedet.");
        }

        return Results.Ok(new AuthResponse(guestTokens.CreateToken(guest), guest.ToDto()));
    }

    private static IResult GetCurrentGuest(HttpContext httpContext, GuestTokenService guestTokens)
    {
        var guest = guestTokens.GetGuest(httpContext);
        return guest is null ? ApiErrors.Unauthorized() : Results.Ok(guest.ToDto());
    }

    /// <summary>Use case 2 "Sletning af profil": deletes the profile and all personal data (GDPR).</summary>
    private static IResult DeleteProfile(HttpContext httpContext, GuestTokenService guestTokens)
    {
        var guest = guestTokens.GetGuest(httpContext);
        if (guest is null)
        {
            return ApiErrors.Unauthorized();
        }

        return guest.DeleteProfile()
            ? Results.NoContent()
            : ApiErrors.NotFound("Profilen findes ikke længere.");
    }

    /// <summary>MVP item 2: the guest's orders stored on the profile.</summary>
    private static IResult GetOrderHistory(HttpContext httpContext, GuestTokenService guestTokens)
    {
        var guest = guestTokens.GetGuest(httpContext);
        if (guest is null)
        {
            return ApiErrors.Unauthorized();
        }

        return Results.Ok(guest.GetOrderHistory().Select(order => order.ToDto()).ToList());
    }

    /// <summary>A single order from the guest's own history (order confirmation page).</summary>
    private static IResult GetOrder(int orderId, HttpContext httpContext, GuestTokenService guestTokens)
    {
        var guest = guestTokens.GetGuest(httpContext);
        if (guest is null)
        {
            return ApiErrors.Unauthorized();
        }

        // Searching only the guest's own history guarantees a guest cannot see other guests' orders.
        var order = guest.GetOrderHistory().FirstOrDefault(order => order.Id == orderId);
        return order is null
            ? ApiErrors.NotFound("Ordren blev ikke fundet.")
            : Results.Ok(order.ToDto());
    }
}
