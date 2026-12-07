namespace Himmelbar.Shared.Realtime;

/// <summary>
/// Shared names for the real-time connection (SignalR) between the API and the two user interfaces.
/// The API's GuestNotifier and BarDisplayNotifier (Observer pattern) send messages with these names,
/// and the guest app and staff app listen for them.
/// </summary>
public static class OrderHubContract
{
    /// <summary>URL path of the hub on the API.</summary>
    public const string HubPath = "/hubs/orders";

    /// <summary>Message sent when an order is created or changes status. Payload: OrderDto.</summary>
    public const string OrderUpdated = "OrderUpdated";

    /// <summary>Hub method the guest app calls with its token to receive updates about its own orders.</summary>
    public const string JoinGuest = "JoinGuest";

    /// <summary>Hub method the staff app calls with the logged-in staff member's token to receive all orders.</summary>
    public const string JoinBar = "JoinBar";

    /// <summary>Group containing the bar's order screens.</summary>
    public const string BarGroup = "bar";

    /// <summary>Group for a single guest, so a guest is only told about their own orders.</summary>
    public static string GuestGroup(int guestId) => $"guest-{guestId}";
}

/// <summary>HTTP headers the API expects.</summary>
public static class ApiHeaders
{
    /// <summary>
    /// Key that separates the staff app from the guest app, so guests cannot even reach the staff endpoints.
    /// On top of the key, each staff member logs in and gets a token with their role ("Brugere og roller").
    /// </summary>
    public const string StaffKey = "X-Staff-Key";
}
