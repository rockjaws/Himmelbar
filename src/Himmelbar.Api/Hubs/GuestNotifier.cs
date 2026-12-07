using Himmelbar.Api.Endpoints;
using Himmelbar.Logic.Interfaces;
using Himmelbar.Logic.Models;
using Himmelbar.Shared.Realtime;
using Microsoft.AspNetCore.SignalR;

namespace Himmelbar.Api.Hubs;

/// <summary>
/// Concrete observer that updates the guest's phone (GuestNotifier in the class diagram).
/// Realizes IOrderObserver and sends the order through SignalR only to the guest who owns it.
/// </summary>
public class GuestNotifier(IHubContext<OrderHub> hubContext, ILogger<GuestNotifier> logger) : IOrderObserver
{
    public void OnOrderUpdated(Order order)
    {
        // OnOrderUpdated returns void (class diagram), so the message is sent in the background.
        // A failed delivery must not stop the order flow - it is logged instead.
        hubContext.Clients
            .Group(OrderHubContract.GuestGroup(order.GuestId))
            .SendAsync(OrderHubContract.OrderUpdated, order.ToDto())
            .ContinueWith(task => logger.LogWarning(task.Exception, "Kunne ikke sende opdatering af ordre {OrderId} til gæsten.", order.Id),
                TaskContinuationOptions.OnlyOnFaulted);
    }
}
