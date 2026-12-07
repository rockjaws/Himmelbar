using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Enums;
using Himmelbar.Shared.Http;

namespace Himmelbar.StaffApp.Services;

/// <summary>
/// Typed HTTP client for the staff endpoints in Himmelbar.Api. Every request carries the staff app's key
/// (header X-Staff-Key, set in Program.cs) and, once logged in, the staff member's token, which the API
/// uses to check the role. The staff app runs on the server (Blazor Server), so neither reaches the browser.
/// </summary>
public class StaffApiClient(HttpClient httpClient, StaffAccessToken accessToken, ILogger<StaffApiClient> logger)
{
    private const string ConnectionErrorMessage = "Kunne ikke få forbindelse til Himmelbar-serveren. Prøv igen.";
    private const string UnknownErrorMessage = "Der opstod en uventet fejl. Prøv igen om lidt.";

    // ----- Login ("Brugere og roller") -----

    public Task<ApiResult<LoginCodeResponse>> RequestLoginCodeAsync(string phoneNumber) =>
        SendAsync<LoginCodeResponse>(HttpMethod.Post, "api/staff/login-code", new RequestLoginCodeRequest(phoneNumber));

    public Task<ApiResult<StaffAuthResponse>> LoginAsync(LoginRequest request) =>
        SendAsync<StaffAuthResponse>(HttpMethod.Post, "api/staff/login", request);

    public Task<ApiResult<StaffDto>> GetCurrentStaffAsync() =>
        SendAsync<StaffDto>(HttpMethod.Get, "api/staff/me");

    // ----- Orders (sequence diagram 3) -----

    public Task<ApiResult<List<OrderDto>>> GetActiveOrdersAsync() =>
        SendAsync<List<OrderDto>>(HttpMethod.Get, "api/orders/active");

    public Task<ApiResult<OrderDto>> UpdateOrderStatusAsync(int orderId, OrderStatus newStatus) =>
        SendAsync<OrderDto>(HttpMethod.Put, $"api/orders/{orderId}/status", new UpdateOrderStatusRequest(newStatus));

    public Task<ApiResult<List<TableDto>>> GetTablesAsync() =>
        SendAsync<List<TableDto>>(HttpMethod.Get, "api/tables");

    // ----- Stock ("Manuel lagerregulering") -----

    public Task<ApiResult<StockOverviewDto>> GetStockAsync() =>
        SendAsync<StockOverviewDto>(HttpMethod.Get, "api/stock");

    public Task<ApiResult<IngredientStockDto>> AdjustIngredientAsync(int ingredientId, StockAdjustmentRequest request) =>
        SendAsync<IngredientStockDto>(HttpMethod.Post, $"api/stock/ingredients/{ingredientId}/adjust", request);

    public Task<ApiResult<UnitItemStockDto>> AdjustUnitItemAsync(int productId, StockAdjustmentRequest request) =>
        SendAsync<UnitItemStockDto>(HttpMethod.Post, $"api/stock/unit-items/{productId}/adjust", request);

    public Task<ApiResult<IngredientStockDto>> CreateIngredientAsync(CreateIngredientRequest request) =>
        SendAsync<IngredientStockDto>(HttpMethod.Post, "api/stock/ingredients", request);

    // ----- Menu ("Menukort og priser", owner only) -----

    public Task<ApiResult<List<AdminProductDto>>> GetMenuProductsAsync() =>
        SendAsync<List<AdminProductDto>>(HttpMethod.Get, "api/menu/products");

    public Task<ApiResult<AdminProductDto>> CreateProductAsync(SaveProductRequest request) =>
        SendAsync<AdminProductDto>(HttpMethod.Post, "api/menu/products", request);

    public Task<ApiResult<AdminProductDto>> UpdateProductAsync(int productId, SaveProductRequest request) =>
        SendAsync<AdminProductDto>(HttpMethod.Put, $"api/menu/products/{productId}", request);

    public Task<ApiResult<AdminProductDto>> SetProductActiveAsync(int productId, bool isActive) =>
        SendAsync<AdminProductDto>(HttpMethod.Put, $"api/menu/products/{productId}/active", new SetProductActiveRequest(isActive));

    // ----- Staff ("Brugere og roller", owner only) -----

    public Task<ApiResult<List<StaffDto>>> GetStaffAsync() =>
        SendAsync<List<StaffDto>>(HttpMethod.Get, "api/staff");

    public Task<ApiResult<StaffDto>> CreateStaffAsync(CreateStaffRequest request) =>
        SendAsync<StaffDto>(HttpMethod.Post, "api/staff", request);

    public Task<ApiResult<StaffDto>> UpdateStaffRoleAsync(int staffId, StaffRole role) =>
        SendAsync<StaffDto>(HttpMethod.Put, $"api/staff/{staffId}/role", new UpdateStaffRoleRequest(role));

    public Task<ApiResult<bool>> DeleteStaffAsync(int staffId) =>
        SendAsync<bool>(HttpMethod.Delete, $"api/staff/{staffId}");

    /// <summary>
    /// Sends a request and turns the answer into an <see cref="ApiResult{T}"/> with a Danish error message.
    /// For 204 No Content, T = bool gives the value true.
    /// </summary>
    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string url, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (accessToken.Value is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.Value);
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
            // The body was not an ErrorResponse - fall back to the standard message.
        }

        return UnknownErrorMessage;
    }
}
