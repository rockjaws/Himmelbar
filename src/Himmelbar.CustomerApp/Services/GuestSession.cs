using System.Security.Cryptography;
using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Http;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace Himmelbar.CustomerApp.Services;

/// <summary>
/// State for one guest's visit (one Blazor circuit): login, chosen table, 18+ answer and cart.
///
/// - The access token is kept in the browser's local storage, so the guest stays logged in and only
///   needs a new code after logging out (MoSCoW, "Brugere og roller").
/// - The table and the cart are kept in session storage, so they belong to this visit only
///   (a new QR scan another day must not reuse yesterday's table).
/// Both storages are encrypted by ASP.NET Core (Protected Browser Storage).
/// </summary>
public sealed class GuestSession(
    ProtectedLocalStorage localStorage,
    ProtectedSessionStorage sessionStorage,
    HimmelbarApiClient api,
    ILogger<GuestSession> logger)
{
    private const string TokenKey = "himmelbar.token";
    private const string TableKey = "himmelbar.table";
    private const string CartKey = "himmelbar.cart";

    private Task? _loadTask;

    public string? Token { get; private set; }
    public GuestDto? Guest { get; private set; }
    public TableDto? Table { get; private set; }
    public Cart Cart { get; } = new();

    /// <summary>
    /// Has the guest answered "Ja" to 18+ during this visit? Only needed before creating a profile
    /// (sequence diagram 1) - logged-in guests already confirmed it when they created their profile.
    /// </summary>
    public bool HasConfirmedAge { get; private set; }

    public bool IsSignedIn => Token is not null && Guest is not null;

    /// <summary>A one-time message for the next page, e.g. "Chips er udsolgt" after a reorder. Read it with <see cref="TakeFlashMessage"/>.</summary>
    public string? FlashMessage { get; set; }

    public string? TakeFlashMessage()
    {
        var message = FlashMessage;
        FlashMessage = null;
        return message;
    }

    /// <summary>Raised when login, table or cart changes, so e.g. the top bar can update itself.</summary>
    public event Action? Changed;

    /// <summary>Loads the saved state from the browser the first time it is needed in this circuit.</summary>
    public Task EnsureLoadedAsync() => _loadTask ??= LoadAsync();

    public void ConfirmAge()
    {
        HasConfirmedAge = true;
        NotifyChanged();
    }

    /// <summary>Looks up the table from the QR code value and remembers it for this visit.</summary>
    public async Task<ApiResult<TableDto>> SelectTableAsync(string qrCode)
    {
        var result = await api.GetTableAsync(qrCode);
        if (result.IsSuccess)
        {
            Table = result.Value;
            await TrySetAsync(sessionStorage, TableKey, qrCode);
            NotifyChanged();
        }

        return result;
    }

    public async Task SignInAsync(AuthResponse auth)
    {
        Token = auth.Token;
        Guest = auth.Guest;
        await TrySetAsync(localStorage, TokenKey, auth.Token);
        NotifyChanged();
    }

    public async Task SignOutAsync()
    {
        Token = null;
        Guest = null;
        HasConfirmedAge = false;
        Cart.Clear();
        await TryDeleteAsync(localStorage, TokenKey);
        await TryDeleteAsync(sessionStorage, CartKey);
        NotifyChanged();
    }

    /// <summary>Changes the cart, saves it in the browser and notifies listeners.</summary>
    public async Task UpdateCartAsync(Action<Cart> change)
    {
        change(Cart);
        await TrySetAsync(sessionStorage, CartKey, Cart.Lines.ToList());
        NotifyChanged();
    }

    private async Task LoadAsync()
    {
        var token = await TryGetAsync<string>(localStorage, TokenKey);
        if (token is not null)
        {
            var me = await api.GetCurrentGuestAsync(token);
            if (me.IsSuccess)
            {
                Token = token;
                Guest = me.Value;
            }
            else if (me.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                // The token has expired or the profile was deleted.
                await TryDeleteAsync(localStorage, TokenKey);
            }
        }

        var tableQr = await TryGetAsync<string>(sessionStorage, TableKey);
        if (tableQr is not null)
        {
            var table = await api.GetTableAsync(tableQr);
            Table = table.Value;
        }

        var cartLines = await TryGetAsync<List<CartLine>>(sessionStorage, CartKey);
        if (cartLines is not null)
        {
            Cart.Restore(cartLines);
        }

        NotifyChanged();
    }

    private void NotifyChanged() => Changed?.Invoke();

    // Browser storage can fail (e.g. private browsing, or data encrypted with old keys).
    // The app must still work, so errors are logged and treated as "nothing stored".

    private async Task<T?> TryGetAsync<T>(ProtectedBrowserStorage storage, string key)
    {
        try
        {
            var result = await storage.GetAsync<T>(key);
            return result.Success ? result.Value : default;
        }
        catch (Exception ex) when (ex is CryptographicException or InvalidOperationException or System.Text.Json.JsonException)
        {
            logger.LogInformation(ex, "Kunne ikke læse {Key} fra browseren - værdien slettes.", key);
            await TryDeleteAsync(storage, key);
            return default;
        }
    }

    private async Task TrySetAsync<T>(ProtectedBrowserStorage storage, string key, T value)
    {
        try
        {
            await storage.SetAsync(key, value!);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Microsoft.JSInterop.JSException)
        {
            logger.LogInformation(ex, "Kunne ikke gemme {Key} i browseren.", key);
        }
    }

    private async Task TryDeleteAsync(ProtectedBrowserStorage storage, string key)
    {
        try
        {
            await storage.DeleteAsync(key);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Microsoft.JSInterop.JSException)
        {
            logger.LogInformation(ex, "Kunne ikke slette {Key} i browseren.", key);
        }
    }
}
