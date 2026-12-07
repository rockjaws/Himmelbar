using Himmelbar.Logic.Interfaces;
using Himmelbar.Shared.Display;
using Himmelbar.Shared.Enums;

namespace Himmelbar.Logic.Models;

/// <summary>
/// A guest's order to a table (Order in the class diagram).
///
/// Order is the "Subject" of the Observer pattern: when an order is submitted or changes status,
/// <see cref="NotifyObservers"/> tells every attached <see cref="IOrderObserver"/>
/// (GuestNotifier and BarDisplayNotifier). Order itself knows nothing about the screens.
///
/// Database access only happens through IOrderRepository and IStockRepository (Repository pattern),
/// which are passed in through the constructor.
/// </summary>
public class Order
{
    // Maximum quantity of one item per line and maximum number of lines per order.
    // The limits protect against typos and abuse of the API.
    public const int MaxQuantityPerLine = 20;
    public const int MaxLinesPerOrder = 50;
    public const int MaxNoteLength = 255; // VARCHAR(255) in the ER diagram

    private readonly IOrderRepository _orderRepository;
    private readonly IStockRepository _stockRepository;
    private readonly List<OrderLine> _orderLines = new();

    // "observers: List" in the class diagram.
    private readonly List<IOrderObserver> _observers = new();

    public Order(IOrderRepository orderRepository, IStockRepository stockRepository)
    {
        _orderRepository = orderRepository;
        _stockRepository = stockRepository;
    }

    public int Id { get; set; }

    /// <summary>The order number shown to the guest, e.g. "100". Assigned by the database in SaveOrder.</summary>
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>When the order was submitted (UTC).</summary>
    public DateTime CreatedAt { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.Received;

    /// <summary>
    /// True if the order contains alcohol. Staff must then check ID in person when serving
    /// (agreed with the Product Owner on 3 December 2026).
    /// </summary>
    public bool IsIdCheckRequired { get; set; }

    /// <summary>The guest who placed the order (association "places", foreign key guestId).</summary>
    public int GuestId { get; set; }

    /// <summary>The table the order is delivered to (association "delivered to", foreign key tableId).</summary>
    public Table? Table { get; set; }

    /// <summary>The staff member handling the order (association "handles"). May be null.</summary>
    public int? StaffId { get; set; }

    public IReadOnlyList<OrderLine> OrderLines => _orderLines;

    /// <summary>
    /// Adds an item to the order (sequence diagram 2, step 1).
    /// If the item contains alcohol, the order is flagged for an ID check when served.
    /// </summary>
    public void AddOrderLine(Product product, int quantity, string? customization = null, string? barNote = null)
    {
        ArgumentNullException.ThrowIfNull(product);

        if (Id != 0)
        {
            throw new InvalidOperationException("Der kan ikke tilføjes varer til en ordre, der allerede er afsendt.");
        }

        if (quantity is < 1 or > MaxQuantityPerLine)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), $"Antal skal være mellem 1 og {MaxQuantityPerLine}.");
        }

        if (_orderLines.Count >= MaxLinesPerOrder)
        {
            throw new InvalidOperationException($"En ordre kan højst have {MaxLinesPerOrder} linjer.");
        }

        _orderLines.Add(new OrderLine
        {
            Product = product,
            Quantity = quantity,
            Customization = CleanNote(customization),
            BarNote = CleanNote(barNote)
        });

        if (product.ContainsAlcohol)
        {
            IsIdCheckRequired = true;
        }
    }

    /// <summary>
    /// Puts an existing order line back on the order when the order is loaded from the database.
    /// Only used by the data layer - new lines must be added with <see cref="AddOrderLine"/>.
    /// </summary>
    public void RestoreOrderLine(OrderLine orderLine) => _orderLines.Add(orderLine);

    /// <summary>Total price of the whole order.</summary>
    public decimal CalculateTotalPrice() => _orderLines.Sum(line => line.CalculateLinePrice());

    /// <summary>
    /// Submits the order (sequence diagram 2, steps 2-15):
    /// <list type="number">
    /// <item>The order is saved through IOrderRepository.SaveOrder (steps 3-6).</item>
    /// <item>Stock is deducted in one transaction through IStockRepository.UpdateStockTransaction (steps 7-10).</item>
    /// <item>On success the observers are notified (step 11) and true is returned (step 12).</item>
    /// <item>If stock is short the transaction has been rolled back. The order is deleted again so it
    /// does not remain without a stock deduction, and false is returned (steps 13-15).</item>
    /// </list>
    /// </summary>
    public bool SubmitOrder()
    {
        if (_orderLines.Count == 0)
        {
            return false;
        }

        if (Table is null)
        {
            throw new InvalidOperationException("Ordren skal have et bord, før den kan afsendes.");
        }

        CreatedAt = DateTime.UtcNow;
        Status = OrderStatus.Received;

        // Steps 3-6: save the order.
        if (!_orderRepository.SaveOrder(this))
        {
            return false;
        }

        // Steps 7-10: deduct stock in a single transaction.
        if (_stockRepository.UpdateStockTransaction(_orderLines))
        {
            // Step 11: the bar's order screen (and any other observers) is notified.
            NotifyObservers();
            return true;
        }

        // Steps 13-15: insufficient stock. The stock deduction has been rolled back in the database;
        // the order is removed again so neither stock nor orders are left half-done.
        _orderRepository.DeleteOrder(Id);
        Id = 0;
        OrderNumber = string.Empty;
        foreach (var line in _orderLines)
        {
            line.Id = 0;
        }

        return false;
    }

    /// <summary>
    /// Changes the order's status (sequence diagram 3, steps 1-11): first saves the new status in the
    /// database, then notifies all observers. Status can only move forward
    /// (Received → Preparing → Ready → Delivered); staff may skip a step.
    /// </summary>
    /// <exception cref="InvalidOperationException">If the status is not a step forward, or the order was changed by someone else.</exception>
    public void UpdateStatus(OrderStatus newStatus)
    {
        if (newStatus <= Status)
        {
            throw new InvalidOperationException(
                $"Ordren kan ikke flyttes fra \"{DanishText.For(Status)}\" til \"{DanishText.For(newStatus)}\" - status kan kun gå fremad.");
        }

        // Steps 2-5: save in the database. If this fails, the order was deleted or already moved by a colleague.
        if (!_orderRepository.UpdateOrderStatus(Id, newStatus, StaffId))
        {
            throw new InvalidOperationException("Ordren er blevet ændret eller slettet i mellemtiden. Opdater skærmen.");
        }

        Status = newStatus;

        // Steps 6-10: notify the guest's phone and the bar's order screen.
        NotifyObservers();
    }

    /// <summary>Attaches an observer that should be notified about changes.</summary>
    public void AttachObserver(IOrderObserver observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        if (!_observers.Contains(observer))
        {
            _observers.Add(observer);
        }
    }

    /// <summary>Detaches an observer.</summary>
    public void DetachObserver(IOrderObserver observer) => _observers.Remove(observer);

    /// <summary>Calls OnOrderUpdated on every attached observer.</summary>
    public void NotifyObservers()
    {
        // Iterate over a copy so an observer can detach itself during the call.
        foreach (var observer in _observers.ToList())
        {
            observer.OnOrderUpdated(this);
        }
    }

    // Empty notes are stored as null, and notes that are too long are cut to the database column length.
    private static string? CleanNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return null;
        }

        var trimmed = note.Trim();
        return trimmed.Length <= MaxNoteLength ? trimmed : trimmed[..MaxNoteLength];
    }
}
