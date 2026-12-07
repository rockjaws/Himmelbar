using Himmelbar.Logic.Interfaces;
using Himmelbar.Logic.Models;
using Himmelbar.Shared.Enums;

namespace Himmelbar.Logic.Tests.Fakes;

// In-memory test doubles for the repository interfaces, so the domain classes can be tested
// without a database. They record the calls, so the tests can verify the order of the sequence diagrams.

internal sealed class FakeUserRepository : IUserRepository
{
    public Dictionary<string, Guest> GuestsByPhone { get; } = new();
    public List<Guest> SavedGuests { get; } = new();
    public List<int> DeletedGuestIds { get; } = new();
    public List<Staff> Staff { get; } = new();
    private int _nextId = 1;

    public bool SaveGuest(Guest guest)
    {
        if (GuestsByPhone.ContainsKey(guest.PhoneNumber))
        {
            return false;
        }

        guest.Id = _nextId++;
        GuestsByPhone[guest.PhoneNumber] = guest;
        SavedGuests.Add(guest);
        return true;
    }

    public Guest? GetGuestByPhone(string phoneNumber) => GuestsByPhone.GetValueOrDefault(phoneNumber);

    public bool DeleteGuestData(int guestId)
    {
        DeletedGuestIds.Add(guestId);
        var guest = GuestsByPhone.Values.FirstOrDefault(g => g.Id == guestId);
        return guest is not null && GuestsByPhone.Remove(guest.PhoneNumber);
    }

    public Staff? GetStaffById(int staffId) => Staff.FirstOrDefault(s => s.Id == staffId);

    public Staff? GetStaffByPhone(string phoneNumber) => Staff.FirstOrDefault(s => s.PhoneNumber == phoneNumber);

    public List<Staff> GetAllStaff() => Staff.ToList();

    public bool SaveStaff(Staff staff)
    {
        if (Staff.Any(s => s.PhoneNumber == staff.PhoneNumber))
        {
            return false;
        }

        staff.Id = Staff.Count + 1;
        Staff.Add(staff);
        return true;
    }

    public bool UpdateStaffRole(int staffId, StaffRole role)
    {
        var staff = GetStaffById(staffId);
        if (staff is null)
        {
            return false;
        }

        staff.Role = role;
        return true;
    }

    public bool DeleteStaff(int staffId) => Staff.RemoveAll(s => s.Id == staffId) > 0;
}

internal sealed class FakeOrderRepository : IOrderRepository
{
    public List<string> Calls { get; } = new();
    public List<Order> SavedOrders { get; } = new();
    public List<int> DeletedOrderIds { get; } = new();
    public List<(int OrderId, OrderStatus Status)> StatusUpdates { get; } = new();
    public List<Order> Orders { get; } = new();
    public List<Table> Tables { get; } = new();
    public bool UpdateOrderStatusResult { get; set; } = true;
    private int _nextId = 1;

    public bool SaveOrder(Order order)
    {
        Calls.Add(nameof(SaveOrder));
        order.Id = _nextId++;
        order.OrderNumber = (order.Id + 99).ToString();
        SavedOrders.Add(order);
        return true;
    }

    public List<Order> GetOrdersByGuest(int guestId) => Orders.Where(o => o.GuestId == guestId).ToList();

    public List<int?> StaffIds { get; } = new();

    public bool UpdateOrderStatus(int orderId, OrderStatus newStatus, int? staffId = null)
    {
        Calls.Add(nameof(UpdateOrderStatus));
        StatusUpdates.Add((orderId, newStatus));
        StaffIds.Add(staffId);
        return UpdateOrderStatusResult;
    }

    public Table? GetTableByQrCode(string qrCode) => Tables.FirstOrDefault(t => t.QrCode == qrCode);

    public bool DeleteOrder(int orderId)
    {
        Calls.Add(nameof(DeleteOrder));
        DeletedOrderIds.Add(orderId);
        return true;
    }

    public Order? GetOrderById(int orderId) => Orders.FirstOrDefault(o => o.Id == orderId);

    public List<Order> GetActiveOrders() => Orders.Where(o => o.Status != OrderStatus.Delivered).ToList();

    public List<Table> GetAllTables() => Tables;
}

internal sealed class FakeStockRepository : IStockRepository
{
    public bool UpdateStockTransactionResult { get; set; } = true;
    public List<IReadOnlyList<OrderLine>> StockTransactions { get; } = new();

    public Ingredient? GetIngredientById(int ingredientId) => null;

    public bool UpdateStockTransaction(IReadOnlyList<OrderLine> orderLines)
    {
        StockTransactions.Add(orderLines);
        return UpdateStockTransactionResult;
    }

    public bool UpdateUnitItemStock(int productId, int quantity) => true;

    public bool CheckStockAvailability(int productId, int quantity) => true;

    public List<Ingredient> GetAllIngredients() => new();

    public bool SaveIngredient(Ingredient ingredient) => true;

    public bool AdjustIngredientStock(int ingredientId, decimal amount) => true;

    public bool UpdateIngredientStock(int ingredientId, decimal quantity) => true;

    public bool AdjustUnitItemStock(int productId, int amount) => true;
}

/// <summary>Observer that records every notification (Observer pattern).</summary>
internal sealed class RecordingObserver : IOrderObserver
{
    public List<OrderStatus> ReceivedStatuses { get; } = new();

    public void OnOrderUpdated(Order order) => ReceivedStatuses.Add(order.Status);
}

internal sealed class FakeSmsSender : ISmsSender
{
    public List<(string PhoneNumber, string Message)> SentMessages { get; } = new();

    public void SendSms(string phoneNumber, string message) => SentMessages.Add((phoneNumber, message));
}

/// <summary>A clock the tests can move forward, e.g. to make a login code expire.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 7, 20, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;

    public void Advance(TimeSpan duration) => Now += duration;
}
