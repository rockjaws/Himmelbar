using Himmelbar.Logic.Interfaces;
using Himmelbar.Shared.Enums;

namespace Himmelbar.Logic.Models;

/// <summary>
/// A table in the bar - indoors or on the rooftop terrace (Table in the class diagram).
/// Every table has a unique QR code that the guest scans to order to exactly that table.
/// </summary>
public class Table
{
    private readonly IOrderRepository _orderRepository;

    public Table(IOrderRepository orderRepository)
    {
        _orderRepository = orderRepository;
    }

    public int Id { get; set; }
    public int TableNumber { get; set; }
    public TableArea Area { get; set; }
    public int SeatCount { get; set; }

    /// <summary>Can orders be placed to this table? (Closed tables, e.g. when the rooftop is closed.)</summary>
    public bool IsOpen { get; set; } = true;

    /// <summary>The value in the table's QR code, e.g. "terrace-04". Used in the URL /menu?table=terrace-04.</summary>
    public string QrCode { get; set; } = string.Empty;

    /// <summary>Orders for this table that have not been delivered yet.</summary>
    public List<Order> GetActiveOrders() =>
        _orderRepository.GetActiveOrders()
            .Where(order => order.Table?.Id == Id)
            .ToList();

    /// <summary>
    /// Opens or closes the table. The change happens in memory - persisting it belongs to
    /// "Åbning af tagterrassen", which is Could Have.
    /// </summary>
    public void SetOpenStatus(bool isOpen) => IsOpen = isOpen;
}
