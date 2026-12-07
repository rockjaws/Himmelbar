using Himmelbar.Api.Hubs;
using Himmelbar.Api.Services;
using Himmelbar.Logic.Interfaces;
using Himmelbar.Logic.Models;
using Himmelbar.Shared.Dtos;

namespace Himmelbar.Api.Endpoints;

/// <summary>
/// Endpoints for orders: the guest's order to the table (sequence diagram 2) and the staff's
/// order overview and status updates (sequence diagram 3).
/// </summary>
public static class OrderEndpoints
{
    public static void MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var guestOrders = app.MapGroup("/api/orders").WithTags("Ordrer");
        guestOrders.MapPost("/", PlaceOrder);

        var staffOrders = app.MapGroup("/api/orders").WithTags("Ordrer").RequireStaffKey().RequireStaff(staff => staff.CanHandleOrders());
        staffOrders.MapGet("/active", GetActiveOrders);
        staffOrders.MapPut("/{orderId:int}/status", UpdateOrderStatus);
    }

    /// <summary>
    /// Use case 3 "Bestilling til bordet" / sequence diagram 2: the guest places the cart as an order
    /// to the table from the QR code. Stock is deducted in one transaction; if something has just
    /// sold out, nothing is saved and the guest is told.
    /// </summary>
    private static IResult PlaceOrder(
        PlaceOrderRequest request,
        HttpContext httpContext,
        GuestTokenService guestTokens,
        IOrderRepository orderRepository,
        IStockRepository stockRepository,
        IProductRepository productRepository,
        BarDisplayNotifier barDisplayNotifier)
    {
        var guest = guestTokens.GetGuest(httpContext);
        if (guest is null)
        {
            return ApiErrors.Unauthorized();
        }

        if (request.Lines is null || request.Lines.Count == 0)
        {
            return ApiErrors.BadRequest("Din kurv er tom.");
        }

        if (request.Lines.Count > Order.MaxLinesPerOrder)
        {
            return ApiErrors.BadRequest($"En bestilling kan højst have {Order.MaxLinesPerOrder} forskellige varer.");
        }

        // The table is found from the QR code, so table number and area are registered automatically.
        var table = string.IsNullOrWhiteSpace(request.QrCode) ? null : orderRepository.GetTableByQrCode(request.QrCode);
        if (table is null)
        {
            return ApiErrors.NotFound("Bordet blev ikke fundet. Scan QR-koden på dit bord igen.");
        }

        if (!table.IsOpen)
        {
            return ApiErrors.Conflict("Der kan ikke bestilles til dette bord lige nu.");
        }

        var products = productRepository.GetAllProducts().ToDictionary(product => product.Id);
        var order = new Order(orderRepository, stockRepository)
        {
            GuestId = guest.Id,
            Table = table
        };

        // Step 1 in sequence diagram 2: addOrderLine(product, quantity) for each item in the cart.
        foreach (var line in request.Lines)
        {
            if (!products.TryGetValue(line.ProductId, out var product) || !product.IsActive)
            {
                return ApiErrors.BadRequest("En af varerne findes ikke længere på menukortet. Opdater din kurv.");
            }

            if (line.Quantity is < 1 or > Order.MaxQuantityPerLine)
            {
                return ApiErrors.BadRequest($"Antal skal være mellem 1 og {Order.MaxQuantityPerLine}.");
            }

            // Functional requirement: alcohol is blocked for guests who have not confirmed 18+.
            if (product.ContainsAlcohol && !guest.IsAgeVerified)
            {
                return ApiErrors.Forbidden("Du skal være fyldt 18 år for at bestille alkohol.");
            }

            order.AddOrderLine(product, line.Quantity, line.Customization, line.BarNote);
        }

        // In sequence diagram 2 only the bar's order screen is notified when the order is received.
        // The guest gets the confirmation directly as the response to this request.
        order.AttachObserver(barDisplayNotifier);

        // Steps 2-15: save the order, deduct stock in a transaction and notify the bar.
        if (!order.SubmitOrder())
        {
            return ApiErrors.Conflict("En eller flere varer er desværre lige blevet udsolgt. Tilpas din kurv og prøv igen.");
        }

        return Results.Created($"/api/guests/me/orders/{order.Id}", order.ToDto());
    }

    /// <summary>The bar's order overview: all orders that have not been delivered yet, oldest first.</summary>
    private static IResult GetActiveOrders(IOrderRepository orderRepository) =>
        Results.Ok(orderRepository.GetActiveOrders().Select(order => order.ToDto()).ToList());

    /// <summary>
    /// Sequence diagram 3: staff change the order's status. The logged-in staff member becomes the one
    /// handling the order (Staff.updateOrderStatus). Order saves the status and then notifies both
    /// GuestNotifier (the guest's phone) and BarDisplayNotifier (all bar screens).
    /// </summary>
    private static IResult UpdateOrderStatus(
        int orderId,
        UpdateOrderStatusRequest request,
        HttpContext httpContext,
        IOrderRepository orderRepository,
        GuestNotifier guestNotifier,
        BarDisplayNotifier barDisplayNotifier)
    {
        if (!Enum.IsDefined(request.NewStatus))
        {
            return ApiErrors.BadRequest("Ukendt status.");
        }

        var order = orderRepository.GetOrderById(orderId);
        if (order is null)
        {
            return ApiErrors.NotFound("Ordren findes ikke længere. Den kan være slettet af gæsten.");
        }

        order.AttachObserver(guestNotifier);
        order.AttachObserver(barDisplayNotifier);

        try
        {
            httpContext.CurrentStaff().UpdateOrderStatus(order, request.NewStatus);
        }
        catch (InvalidOperationException ex)
        {
            // Invalid status change (backwards) or the order was changed by a colleague in the meantime.
            return ApiErrors.Conflict(ex.Message);
        }

        return Results.Ok(order.ToDto());
    }
}
