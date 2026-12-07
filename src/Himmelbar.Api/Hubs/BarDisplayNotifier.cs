using Himmelbar.Api.Endpoints;
using Himmelbar.Logic.Interfaces;
using Himmelbar.Logic.Models;
using Himmelbar.Shared.Realtime;
using Microsoft.AspNetCore.SignalR;

namespace Himmelbar.Api.Hubs;

/// <summary>
/// Concrete observer that updates the bar's order screen (BarDisplayNotifier in the class diagram).
/// Realizes IOrderObserver and sends the order through SignalR to every connected bar screen.
/// </summary>
public class BarDisplayNotifier(IHubContext<OrderHub> hubContext, ILogger<BarDisplayNotifier> logger) : IOrderObserver
{
    public void OnOrderUpdated(Order order)
    {
        // OnOrderUpdated returns void (class diagram), so the message is sent in the background.
        // A failed delivery must not stop the order flow - it is logged instead.
        hubContext.Clients
            .Group(OrderHubContract.BarGroup)
            .SendAsync(OrderHubContract.OrderUpdated, order.ToDto())
            .ContinueWith(task => logger.LogWarning(task.Exception, "Kunne ikke sende ordre {OrderId} til barens skærm.", order.Id),
                TaskContinuationOptions.OnlyOnFaulted);
    }
}
