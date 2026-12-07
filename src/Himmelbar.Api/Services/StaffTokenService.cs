using System.Security.Cryptography;
using Himmelbar.Logic.Interfaces;
using Himmelbar.Logic.Models;
using Microsoft.AspNetCore.DataProtection;

namespace Himmelbar.Api.Services;

/// <summary>
/// Issues and reads the access token a staff member gets after logging in to the staff app
/// (Should Have "Brugere og roller"). Works like GuestTokenService, but with its own protector purpose,
/// so a guest token can never be used as a staff token or the other way round.
/// </summary>
public class StaffTokenService
{
    // One shift: staff log in again on the next shift.
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(12);

    private readonly ITimeLimitedDataProtector _protector;
    private readonly IUserRepository _userRepository;

    public StaffTokenService(IDataProtectionProvider dataProtectionProvider, IUserRepository userRepository)
    {
        _protector = dataProtectionProvider.CreateProtector("Himmelbar.StaffToken").ToTimeLimitedDataProtector();
        _userRepository = userRepository;
    }

    public string CreateToken(Staff staff) => _protector.Protect($"{staff.Id}:{staff.PhoneNumber}", TokenLifetime);

    /// <summary>
    /// Returns the staff member the token belongs to, read fresh from the database so a changed role
    /// takes effect immediately. Returns null if the token is invalid or expired, or the staff member
    /// was deleted or got a new phone number.
    /// </summary>
    public Staff? GetStaff(string? token)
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
        if (parts.Length != 2 || !int.TryParse(parts[0], out var staffId))
        {
            return null;
        }

        var staff = _userRepository.GetStaffById(staffId);
        return staff is not null && staff.PhoneNumber == parts[1] ? staff : null;
    }

    /// <summary>Reads the token from the request's Authorization header.</summary>
    public Staff? GetStaff(HttpContext httpContext)
    {
        const string bearerPrefix = "Bearer ";
        var header = httpContext.Request.Headers.Authorization.ToString();
        return header.StartsWith(bearerPrefix, StringComparison.OrdinalIgnoreCase)
            ? GetStaff(header[bearerPrefix.Length..].Trim())
            : null;
    }
}
