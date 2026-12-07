namespace Himmelbar.StaffApp.Services;

/// <summary>
/// The logged-in staff member's access token for the current staff app session (Blazor circuit).
/// A separate small holder, so both StaffApiClient (sends it) and StaffSession (sets it) can use it
/// without depending on each other.
/// </summary>
public sealed class StaffAccessToken
{
    public string? Value { get; set; }
}
