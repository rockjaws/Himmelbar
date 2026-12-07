using Himmelbar.Api.Services;
using Himmelbar.Shared.Realtime;
using Microsoft.AspNetCore.SignalR;

namespace Himmelbar.Api.Hubs;

/// <summary>
/// SignalR hub that the guest app and staff app connect to in order to receive real-time updates.
/// The hub only decides who may join which group; the messages themselves are sent by
/// GuestNotifier and BarDisplayNotifier (Observer pattern).
/// </summary>
public class OrderHub(GuestTokenService guestTokens, StaffTokenService staffTokens) : Hub
{
    /// <summary>A guest joins their own group and only receives updates about their own orders.</summary>
    public async Task<bool> JoinGuest(string token)
    {
        var guest = guestTokens.GetGuest(token);
        if (guest is null)
        {
            return false;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, OrderHubContract.GuestGroup(guest.Id));
        return true;
    }

    /// <summary>The bar's order screen joins the bar group and receives all orders. Requires a logged-in staff member.</summary>
    public async Task<bool> JoinBar(string staffToken)
    {
        var staff = staffTokens.GetStaff(staffToken);
        if (staff is null || !staff.CanHandleOrders())
        {
            return false;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, OrderHubContract.BarGroup);
        return true;
    }
}
