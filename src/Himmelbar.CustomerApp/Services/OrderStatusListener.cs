using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Realtime;
using Microsoft.AspNetCore.SignalR.Client;

namespace Himmelbar.CustomerApp.Services;

/// <summary>
/// Receives real-time status updates for the guest's own orders from the API's GuestNotifier
/// (Observer pattern, sequence diagram 3). One connection per guest visit (Blazor circuit).
/// Live updates are a convenience: if the connection fails, the pages still show the status from
/// when they were loaded.
/// </summary>
public sealed class OrderStatusListener(IConfiguration configuration, ILogger<OrderStatusListener> logger) : IAsyncDisposable
{
    private HubConnection? _connection;
    private string? _token;

    /// <summary>Raised when one of the guest's orders has changed.</summary>
    public event Action<OrderDto>? OrderUpdated;

    public async Task StartAsync(string token)
    {
        if (_connection is not null && _token == token)
        {
            return; // Already listening for this guest.
        }

        await StopAsync();
        _token = token;

        var apiBaseUrl = new Uri(configuration["Api:BaseUrl"] ?? "http://localhost:5097");
        _connection = new HubConnectionBuilder()
            .WithUrl(new Uri(apiBaseUrl, OrderHubContract.HubPath))
            .WithAutomaticReconnect()
            .Build();

        _connection.On<OrderDto>(OrderHubContract.OrderUpdated, order => OrderUpdated?.Invoke(order));

        // After a reconnect the server has forgotten the group membership, so join again.
        _connection.Reconnected += async _ => await JoinAsync();

        try
        {
            await _connection.StartAsync();
            await JoinAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Kunne ikke starte live-opdateringer af ordrestatus.");
        }
    }

    private async Task JoinAsync()
    {
        if (_connection is not null && _token is not null)
        {
            await _connection.InvokeAsync<bool>(OrderHubContract.JoinGuest, _token);
        }
    }

    public async Task StopAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }

    public async ValueTask DisposeAsync() => await StopAsync();
}
