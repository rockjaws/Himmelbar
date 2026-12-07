using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Realtime;
using Microsoft.AspNetCore.SignalR.Client;

namespace Himmelbar.StaffApp.Services;

/// <summary>
/// Receives new orders and status changes in real time from the API's BarDisplayNotifier
/// (Observer pattern, sequence diagrams 2 and 3), so the bar's order screen updates without refreshing.
/// One connection per open order screen (Blazor circuit).
/// </summary>
public sealed class BarDisplayListener(IConfiguration configuration, StaffAccessToken accessToken, ILogger<BarDisplayListener> logger) : IAsyncDisposable
{
    private HubConnection? _connection;

    /// <summary>Raised when an order is created or changes status.</summary>
    public event Action<OrderDto>? OrderUpdated;

    /// <summary>Raised when the connection is lost or restored. After a reconnect the screen should reload, since messages may have been missed.</summary>
    public event Action<bool>? ConnectionChanged;

    public bool IsConnected => _connection?.State == HubConnectionState.Connected;

    public async Task StartAsync()
    {
        if (_connection is not null)
        {
            return;
        }

        var apiBaseUrl = new Uri(configuration["Api:BaseUrl"] ?? "http://localhost:5097");
        _connection = new HubConnectionBuilder()
            .WithUrl(new Uri(apiBaseUrl, OrderHubContract.HubPath))
            .WithAutomaticReconnect()
            .Build();

        _connection.On<OrderDto>(OrderHubContract.OrderUpdated, order => OrderUpdated?.Invoke(order));

        _connection.Reconnecting += _ =>
        {
            ConnectionChanged?.Invoke(false);
            return Task.CompletedTask;
        };

        // After a reconnect the server has forgotten the group membership, so join again.
        _connection.Reconnected += async _ =>
        {
            await JoinBarAsync();
            ConnectionChanged?.Invoke(true);
        };

        _connection.Closed += _ =>
        {
            ConnectionChanged?.Invoke(false);
            return Task.CompletedTask;
        };

        try
        {
            await _connection.StartAsync();
            await JoinBarAsync();
            ConnectionChanged?.Invoke(true);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Kunne ikke forbinde barens ordreskærm til live-opdateringer.");
            ConnectionChanged?.Invoke(false);
        }
    }

    private async Task JoinBarAsync()
    {
        if (_connection is null)
        {
            return;
        }

        // The API only lets logged-in staff join the bar group.
        var joined = await _connection.InvokeAsync<bool>(OrderHubContract.JoinBar, accessToken.Value ?? string.Empty);
        if (!joined)
        {
            logger.LogWarning("API'et afviste personalets login ved tilmelding til live-opdateringer.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }
}
