using System.Net;
using System.Security.Cryptography;
using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Enums;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace Himmelbar.StaffApp.Services;

/// <summary>
/// The logged-in staff member for one staff app session (Blazor circuit) - Should Have "Brugere og roller".
/// The token is kept (encrypted) in the browser's local storage, so the bar screen stays logged in for
/// the shift (the token expires after 12 hours).
/// </summary>
public sealed class StaffSession(
    ProtectedLocalStorage localStorage,
    StaffApiClient api,
    StaffAccessToken accessToken,
    NavigationManager navigation,
    ILogger<StaffSession> logger)
{
    private const string TokenKey = "himmelbar.staff-token";
    private Task? _loadTask;

    public StaffDto? Staff { get; private set; }

    public bool IsSignedIn => Staff is not null && accessToken.Value is not null;

    /// <summary>The token, used by BarDisplayListener to join the bar group on the API's hub.</summary>
    public string? Token => accessToken.Value;

    /// <summary>Raised when a staff member logs in or out, so the navigation can update.</summary>
    public event Action? Changed;

    public Task EnsureLoadedAsync() => _loadTask ??= LoadAsync();

    /// <summary>
    /// Guard for pages: sends staff who are not logged in to the login page and returns false.
    /// Returns false too if the role lacks <paramref name="permission"/>; the page then shows "Ingen adgang".
    /// </summary>
    public async Task<bool> RequireAccessAsync(Func<StaffRole, bool>? permission = null)
    {
        await EnsureLoadedAsync();

        if (!IsSignedIn)
        {
            navigation.NavigateTo("/login");
            return false;
        }

        return permission is null || permission(Staff!.Role);
    }

    public async Task SignInAsync(StaffAuthResponse auth)
    {
        accessToken.Value = auth.Token;
        Staff = auth.Staff;
        await TryAsync(() => localStorage.SetAsync(TokenKey, auth.Token).AsTask());
        Changed?.Invoke();
    }

    public async Task SignOutAsync()
    {
        accessToken.Value = null;
        Staff = null;
        await TryAsync(() => localStorage.DeleteAsync(TokenKey).AsTask());
        Changed?.Invoke();
    }

    private async Task LoadAsync()
    {
        string? token = null;
        try
        {
            var stored = await localStorage.GetAsync<string>(TokenKey);
            token = stored.Success ? stored.Value : null;
        }
        catch (Exception ex) when (ex is CryptographicException or InvalidOperationException or System.Text.Json.JsonException)
        {
            logger.LogInformation(ex, "Kunne ikke læse personalets login fra browseren.");
        }

        if (token is null)
        {
            return;
        }

        // Check the token against the API, which also returns the current role.
        accessToken.Value = token;
        var me = await api.GetCurrentStaffAsync();
        if (me.IsSuccess)
        {
            Staff = me.Value;
        }
        else
        {
            accessToken.Value = null;
            if (me.StatusCode == HttpStatusCode.Unauthorized)
            {
                // Expired token (new shift) or deleted staff member.
                await TryAsync(() => localStorage.DeleteAsync(TokenKey).AsTask());
            }
        }

        Changed?.Invoke();
    }

    private async Task TryAsync(Func<Task> storageCall)
    {
        try
        {
            await storageCall();
        }
        catch (Exception ex) when (ex is InvalidOperationException or Microsoft.JSInterop.JSException)
        {
            logger.LogInformation(ex, "Kunne ikke opdatere personalets login i browseren.");
        }
    }
}
