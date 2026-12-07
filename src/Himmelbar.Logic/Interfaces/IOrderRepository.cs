using Himmelbar.Logic.Models;
using Himmelbar.Shared.Enums;

namespace Himmelbar.Logic.Interfaces;

/// <summary>
/// Repository for orders and tables (IOrderRepository in the class diagram).
/// Realized by SqlDatabaseHandler in the API project.
/// </summary>
public interface IOrderRepository
{
    /// <summary>
    /// Saves the order and its order lines (sequence diagram 2, steps 3-6).
    /// Sets Order.Id, Order.OrderNumber and OrderLine.Id.
    /// </summary>
    bool SaveOrder(Order order);

    /// <summary>Gets all orders of a guest, newest first (the guest's order history).</summary>
    List<Order> GetOrdersByGuest(int guestId);

    /// <summary>
    /// Saves a new status (sequence diagram 3, steps 2-5). Returns false if the order does not exist,
    /// or if the status in the database is already past newStatus (status may only move forward).
    /// <paramref name="staffId"/> is the staff member who now handles the order (association "handles");
    /// it was added for "Brugere og roller" and is optional so the diagram's two-parameter call still works.
    /// </summary>
    bool UpdateOrderStatus(int orderId, OrderStatus newStatus, int? staffId = null);

    /// <summary>Finds the table from the value in its QR code. Returns null if the code is unknown.</summary>
    Table? GetTableByQrCode(string qrCode);

    // ----------------------------------------------------------------------------------------
    // The methods below were added during implementation and are not yet in the class diagram.
    // ----------------------------------------------------------------------------------------

    /// <summary>
    /// Deletes an order again. Used in the "insufficient stock (rollback)" branch of sequence diagram 2,
    /// so an order whose stock deduction was rolled back does not remain in the database.
    /// </summary>
    bool DeleteOrder(int orderId);

    /// <summary>Gets a single order. Used when staff change the status of a specific order.</summary>
    Order? GetOrderById(int orderId);

    /// <summary>Gets all orders that have not been delivered yet (bar order overview and Table.getActiveOrders).</summary>
    List<Order> GetActiveOrders();

    /// <summary>Gets all tables. Used to generate the QR codes for the tables.</summary>
    List<Table> GetAllTables();
}
