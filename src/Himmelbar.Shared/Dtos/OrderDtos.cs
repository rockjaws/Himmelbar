using Himmelbar.Shared.Enums;

namespace Himmelbar.Shared.Dtos;

/// <summary>A line in a new order: product, quantity and optional notes for the bar.</summary>
public record OrderLineRequest(int ProductId, int Quantity, string? Customization = null, string? BarNote = null);

/// <summary>
/// A new order from the guest's cart. QrCode identifies the table, so table number and area
/// are registered automatically (functional requirement "Bordbestilling").
/// </summary>
public record PlaceOrderRequest(string QrCode, IReadOnlyList<OrderLineRequest> Lines);

/// <summary>An order line as shown to the guest and on the bar's order screen.</summary>
public record OrderLineDto(
    int ProductId,
    string ProductName,
    ProductCategory Category,
    int Quantity,
    decimal LinePrice,
    string? Customization,
    string? BarNote);

/// <summary>
/// An order as shown to the guest and to staff. Deliberately contains no guest name or phone
/// number (data minimisation under GDPR) - staff only need the table and the contents.
/// CreatedAt is always UTC.
/// </summary>
public record OrderDto(
    int Id,
    string OrderNumber,
    DateTime CreatedAt,
    OrderStatus Status,
    bool IsIdCheckRequired,
    int TableNumber,
    TableArea TableArea,
    IReadOnlyList<OrderLineDto> Lines,
    decimal TotalPrice);

/// <summary>A staff member changing the status of an order (sequence diagram 3: updateStatus(newStatus)).</summary>
public record UpdateOrderStatusRequest(OrderStatus NewStatus);

/// <summary>Error returned by the API. Message is always user-friendly Danish text.</summary>
public record ErrorResponse(string Message);
