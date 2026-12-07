using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Http;

namespace Himmelbar.CustomerApp.Services;

/// <summary>
/// Typed HTTP client for Himmelbar.Api. The guest app never talks to the database directly - all
/// data goes through the API (layer 1 → layer 3 in the architecture diagram).
/// </summary>
public class HimmelbarApiClient(HttpClient httpClient, ILogger<HimmelbarApiClient> logger)
{
    private const string ConnectionErrorMessage = "Kunne ikke få forbindelse til Himmelbar. Tjek din forbindelse og prøv igen.";
    private const string UnknownErrorMessage = "Der opstod en uventet fejl. Prøv igen om lidt.";

    /// <summary>All tables, so the guest can pick one from a list instead of scanning the QR code.</summary>
    public Task<ApiResult<List<TableDto>>> GetTablesAsync() =>
        SendAsync<List<TableDto>>(HttpMethod.Get, "api/tables");

    public Task<ApiResult<TableDto>> GetTableAsync(string qrCode) =>
        SendAsync<TableDto>(HttpMethod.Get, $"api/tables/{Uri.EscapeDataString(qrCode)}");

    public Task<ApiResult<List<ProductDto>>> GetProductsAsync() =>
        SendAsync<List<ProductDto>>(HttpMethod.Get, "api/products");

    public Task<ApiResult<StockAvailabilityDto>> CheckAvailabilityAsync(int productId, int quantity) =>
        SendAsync<StockAvailabilityDto>(HttpMethod.Get, $"api/products/{productId}/availability?quantity={quantity}");

    public Task<ApiResult<LoginCodeResponse>> RequestLoginCodeAsync(string phoneNumber) =>
        SendAsync<LoginCodeResponse>(HttpMethod.Post, "api/guests/login-code", body: new RequestLoginCodeRequest(phoneNumber));

    public Task<ApiResult<AuthResponse>> CreateProfileAsync(CreateProfileRequest request) =>
        SendAsync<AuthResponse>(HttpMethod.Post, "api/guests", body: request);

    public Task<ApiResult<AuthResponse>> LoginAsync(LoginRequest request) =>
        SendAsync<AuthResponse>(HttpMethod.Post, "api/guests/login", body: request);

    public Task<ApiResult<GuestDto>> GetCurrentGuestAsync(string token) =>
        SendAsync<GuestDto>(HttpMethod.Get, "api/guests/me", token);

    public Task<ApiResult<bool>> DeleteProfileAsync(string token) =>
        SendAsync<bool>(HttpMethod.Delete, "api/guests/me", token);

    public Task<ApiResult<List<OrderDto>>> GetOrderHistoryAsync(string token) =>
        SendAsync<List<OrderDto>>(HttpMethod.Get, "api/guests/me/orders", token);

    public Task<ApiResult<OrderDto>> GetOrderAsync(string token, int orderId) =>
        SendAsync<OrderDto>(HttpMethod.Get, $"api/guests/me/orders/{orderId}", token);

    public Task<ApiResult<OrderDto>> PlaceOrderAsync(string token, PlaceOrderRequest request) =>
        SendAsync<OrderDto>(HttpMethod.Post, "api/orders", token, request);

    /// <summary>
    /// Sends a request and turns the answer into an <see cref="ApiResult{T}"/>. Error responses from the
    /// API already contain a Danish message (ErrorResponse); network errors get a standard message.
    /// For 204 No Content, T = bool gives the value true.
    /// </summary>
    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string url, string? token = null, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }

        try
        {
            using var response = await httpClient.SendAsync(request);

            if (response.IsSuccessStatusCode)
            {
                if (response.StatusCode == HttpStatusCode.NoContent && typeof(T) == typeof(bool))
                {
                    return ApiResult<T>.Success((T)(object)true);
                }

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
            // The body was not an ErrorResponse (e.g. an empty 404) - fall back to the standard message.
        }

        return UnknownErrorMessage;
    }
}
