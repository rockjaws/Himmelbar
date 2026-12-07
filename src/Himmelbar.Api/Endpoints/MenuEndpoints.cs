using Himmelbar.Api.Services;
using Himmelbar.Logic.Interfaces;
using Himmelbar.Shared.Dtos;

namespace Himmelbar.Api.Endpoints;

/// <summary>
/// Endpoints for the menu and the tables (QR codes).
/// </summary>
public static class MenuEndpoints
{
    public static void MapMenuEndpoints(this IEndpointRouteBuilder app)
    {
        var products = app.MapGroup("/api/products").WithTags("Menukort");
        products.MapGet("/", GetProducts);
        products.MapGet("/{productId:int}/availability", CheckAvailability);

        var tables = app.MapGroup("/api/tables").WithTags("Borde");
        tables.MapGet("/{qrCode}", GetTableByQrCode);

        // The list of all tables is only for staff (printing QR codes).
        var staffTables = app.MapGroup("/api/tables").WithTags("Borde").RequireStaffKey();
        staffTables.MapGet("/", GetAllTables);
    }

    /// <summary>The whole menu including whether each item is currently available.</summary>
    private static IResult GetProducts(IProductRepository productRepository) =>
        Results.Ok(productRepository.GetAllProducts().Select(product => product.ToDto()).ToList());

    /// <summary>
    /// Is there stock for the requested quantity? Used by the cart when the guest increases a quantity,
    /// so sold-out items cannot be added (Nielsen: Error prevention).
    /// </summary>
    private static IResult CheckAvailability(int productId, int? quantity, IStockRepository stockRepository)
    {
        var requestedQuantity = quantity ?? 1;
        return Results.Ok(new StockAvailabilityDto(
            productId,
            requestedQuantity,
            stockRepository.CheckStockAvailability(productId, requestedQuantity)));
    }

    /// <summary>
    /// Looks up the table from the QR code value (e.g. "terrace-04"), so the guest never has to type
    /// a table number (Nielsen: Error prevention).
    /// </summary>
    private static IResult GetTableByQrCode(string qrCode, IOrderRepository orderRepository)
    {
        var table = orderRepository.GetTableByQrCode(qrCode);
        return table is null
            ? ApiErrors.NotFound("Bordet blev ikke fundet. Scan QR-koden på dit bord igen.")
            : Results.Ok(table.ToDto());
    }

    private static IResult GetAllTables(IOrderRepository orderRepository) =>
        Results.Ok(orderRepository.GetAllTables().Select(table => table.ToDto()).ToList());
}
