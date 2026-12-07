using System.Security.Cryptography;
using Himmelbar.Logic.Interfaces;
using Himmelbar.Logic.Models;
using Microsoft.AspNetCore.DataProtection;

namespace Himmelbar.Api.Services;

/// <summary>
/// Issues and reads the guest's access token after login.
///
/// The token is the guest's id and phone number, encrypted and signed with ASP.NET Core Data Protection,
/// so it cannot be read or forged by the client. No extra table is needed for sessions (the ER diagram
/// has exactly 11 tables). The token is sent as "Authorization: Bearer &lt;token&gt;".
/// </summary>
public class GuestTokenService
{
    // The guest stays logged in on their phone; the code is only needed again after logging out
    // (MoSCoW, "Brugere og roller").
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromDays(30);

    private readonly ITimeLimitedDataProtector _protector;
    private readonly IUserRepository _userRepository;

    public GuestTokenService(IDataProtectionProvider dataProtectionProvider, IUserRepository userRepository)
    {
        _protector = dataProtectionProvider.CreateProtector("Himmelbar.GuestToken").ToTimeLimitedDataProtector();
        _userRepository = userRepository;
    }

    public string CreateToken(Guest guest) => _protector.Protect($"{guest.Id}:{guest.PhoneNumber}", TokenLifetime);

    /// <summary>
    /// Returns the guest the token belongs to, or null if the token is invalid or expired, or if the
    /// profile has been deleted. Both id and phone number must match, so an old token cannot be used
    /// for a new profile with the same number.
    /// </summary>
    public Guest? GetGuest(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        string payload;
        try
        {
            payload = _protector.Unprotect(token);
        }
        catch (CryptographicException)
        {
            return null; // Forged, damaged or expired token.
        }

        var parts = payload.Split(':', 2);
        if (parts.Length != 2 || !int.TryParse(parts[0], out var guestId))
        {
            return null;
        }

        var guest = _userRepository.GetGuestByPhone(parts[1]);
        return guest?.Id == guestId ? guest : null;
    }

    /// <summary>Reads the token from the request's Authorization header.</summary>
    public Guest? GetGuest(HttpContext httpContext)
    {
        const string bearerPrefix = "Bearer ";
        var header = httpContext.Request.Headers.Authorization.ToString();
        return header.StartsWith(bearerPrefix, StringComparison.OrdinalIgnoreCase)
            ? GetGuest(header[bearerPrefix.Length..].Trim())
            : null;
    }
}
