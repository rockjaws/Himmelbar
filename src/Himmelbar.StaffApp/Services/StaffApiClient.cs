using System.Net.Http.Json;
using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Enums;
using Himmelbar.Shared.Http;

namespace Himmelbar.StaffApp.Services;

/// <summary>
/// Typed HTTP client for the staff endpoints in Himmelbar.Api. Every request carries the staff key
/// (header X-Staff-Key, set in Program.cs). The staff app runs on the server (Blazor Server), so the key
/// never reaches the browser.
/// </summary>
public class StaffApiClient(HttpClient httpClient, ILogger<StaffApiClient> logger)
{
    private const string ConnectionErrorMessage = "Kunne ikke få forbindelse til Himmelbar-serveren. Prøv igen.";
    private const string UnknownErrorMessage = "Der opstod en uventet fejl. Prøv igen om lidt.";

    public Task<ApiResult<List<OrderDto>>> GetActiveOrdersAsync() =>
        SendAsync<List<OrderDto>>(HttpMethod.Get, "api/orders/active");

    /// <summary>Sequence diagram 3: updateStatus(newStatus) on an order.</summary>
    public Task<ApiResult<OrderDto>> UpdateOrderStatusAsync(int orderId, OrderStatus newStatus) =>
        SendAsync<OrderDto>(HttpMethod.Put, $"api/orders/{orderId}/status", new UpdateOrderStatusRequest(newStatus));

    public Task<ApiResult<List<TableDto>>> GetTablesAsync() =>
        SendAsync<List<TableDto>>(HttpMethod.Get, "api/tables");

    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string url, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }

        try
        {
            using var response = await httpClient.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                var value = await response.Content.ReadFromJsonAsync<T>();
                return value is null
                    ? ApiResult<T>.Failure(UnknownErrorMessage, response.StatusCode)
                    : ApiResult<T>.Success(value);
            }

            return ApiResult<T>.Failure(await ReadErrorMessageAsync(response), response.StatusCode);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Kald til API'et fejlede: {Method} {Url}", method, url);
            return ApiResult<T>.Failure(ConnectionErrorMessage);
        }
    }

    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage response)
    {
        try
        {
            var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
            if (!string.IsNullOrWhiteSpace(error?.Message))
            {
                return error.Message;
            }
        }
        catch (Exception)
        {
            // The body was not an ErrorResponse - fall back to the standard message.
        }

        return UnknownErrorMessage;
    }
}
