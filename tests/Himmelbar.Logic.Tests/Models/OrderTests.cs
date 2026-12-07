using Himmelbar.Logic.Models;
using Himmelbar.Logic.Tests.Fakes;
using Himmelbar.Shared.Enums;

namespace Himmelbar.Logic.Tests.Models;

/// <summary>
/// Tests of Order: adding lines, prices, ID check, sequence diagram 2 (submit order) and
/// sequence diagram 3 (status update with Observer pattern).
/// </summary>
public class OrderTests
{
    private readonly FakeOrderRepository _orderRepository = new();
    private readonly FakeStockRepository _stockRepository = new();

    private Order CreateOrder() => new(_orderRepository, _stockRepository)
    {
        GuestId = 1,
        Table = new Table(_orderRepository) { Id = 1, TableNumber = 215, Area = TableArea.Rooftop, QrCode = "terrace-15" }
    };

    [Fact]
    public void AddOrderLine_WithAlcohol_FlagsOrderForIdCheck()
    {
        var order = CreateOrder();

        order.AddOrderLine(TestProducts.Chips(), 1);
        Assert.False(order.IsIdCheckRequired);

        order.AddOrderLine(TestProducts.Beer(), 1);
        Assert.True(order.IsIdCheckRequired);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(Order.MaxQuantityPerLine + 1)]
    public void AddOrderLine_InvalidQuantity_Throws(int quantity)
    {
        var order = CreateOrder();

        Assert.Throws<ArgumentOutOfRangeException>(() => order.AddOrderLine(TestProducts.Chips(), quantity));
    }

    [Fact]
    public void AddOrderLine_EmptyNotes_AreStoredAsNull()
    {
        var order = CreateOrder();

        order.AddOrderLine(TestProducts.Chips(), 1, customization: "  ", barNote: " Ekstra salt ");

        Assert.Null(order.OrderLines[0].Customization);
        Assert.Equal("Ekstra salt", order.OrderLines[0].BarNote);
    }

    [Fact]
    public void CalculateTotalPrice_SumsAllLines()
    {
        var order = CreateOrder();
        order.AddOrderLine(TestProducts.Beer(price: 45m), 2);   // 90
        order.AddOrderLine(TestProducts.Chips(price: 30m), 1);  // 30

        Assert.Equal(120m, order.CalculateTotalPrice());
    }

    [Fact]
    public void SubmitOrder_WithoutLines_ReturnsFalseAndSavesNothing()
    {
        var order = CreateOrder();

        Assert.False(order.SubmitOrder());
        Assert.Empty(_orderRepository.SavedOrders);
        Assert.Empty(_stockRepository.StockTransactions);
    }

    [Fact]
    public void SubmitOrder_SufficientStock_SavesDeductsStockAndNotifiesObservers()
    {
        var order = CreateOrder();
        var barDisplay = new RecordingObserver();
        order.AddOrderLine(TestProducts.Beer(), 2);
        order.AttachObserver(barDisplay);

        var result = order.SubmitOrder();

        // Sequence diagram 2: saveOrder (3-6) → updateStockTransaction (7-10) → onOrderUpdated (11) → true (12).
        Assert.True(result);
        Assert.Equal(new[] { "SaveOrder" }, _orderRepository.Calls);
        Assert.Single(_stockRepository.StockTransactions);
        Assert.Equal(new[] { OrderStatus.Received }, barDisplay.ReceivedStatuses);
        Assert.Equal("100", order.OrderNumber);
        Assert.Equal(OrderStatus.Received, order.Status);
    }

    [Fact]
    public void SubmitOrder_InsufficientStock_DeletesOrderAndDoesNotNotify()
    {
        _stockRepository.UpdateStockTransactionResult = false;
        var order = CreateOrder();
        var barDisplay = new RecordingObserver();
        order.AddOrderLine(TestProducts.Beer(), 1);
        order.AttachObserver(barDisplay);

        var result = order.SubmitOrder();

        // Sequence diagram 2, "insufficient stock (rollback)": false is returned and the saved order is removed again.
        Assert.False(result);
        Assert.Equal(new[] { "SaveOrder", "DeleteOrder" }, _orderRepository.Calls);
        Assert.Equal(new[] { 1 }, _orderRepository.DeletedOrderIds);
        Assert.Empty(barDisplay.ReceivedStatuses);
        Assert.Equal(0, order.Id);
    }

    [Fact]
    public void SubmitOrder_WithoutTable_Throws()
    {
        var order = new Order(_orderRepository, _stockRepository) { GuestId = 1 };
        order.AddOrderLine(TestProducts.Chips(), 1);

        Assert.Throws<InvalidOperationException>(() => order.SubmitOrder());
    }

    [Fact]
    public void AddOrderLine_AfterSubmit_Throws()
    {
        var order = CreateOrder();
        order.AddOrderLine(TestProducts.Chips(), 1);
        order.SubmitOrder();

        Assert.Throws<InvalidOperationException>(() => order.AddOrderLine(TestProducts.Chips(), 1));
    }

    [Fact]
    public void UpdateStatus_Forward_PersistsThenNotifiesAllObservers()
    {
        var order = CreateOrder();
        order.Id = 7;
        var guestNotifier = new RecordingObserver();
        var barDisplayNotifier = new RecordingObserver();
        order.AttachObserver(guestNotifier);
        order.AttachObserver(barDisplayNotifier);

        order.UpdateStatus(OrderStatus.Ready);

        // Sequence diagram 3: updateOrderStatus(orderId, Ready) → notifyObservers → onOrderUpdated on both observers.
        Assert.Equal(new[] { (7, OrderStatus.Ready) }, _orderRepository.StatusUpdates);
        Assert.Equal(OrderStatus.Ready, order.Status);
        Assert.Equal(new[] { OrderStatus.Ready }, guestNotifier.ReceivedStatuses);
        Assert.Equal(new[] { OrderStatus.Ready }, barDisplayNotifier.ReceivedStatuses);
    }

    [Theory]
    [InlineData(OrderStatus.Ready, OrderStatus.Preparing)]
    [InlineData(OrderStatus.Ready, OrderStatus.Ready)]
    [InlineData(OrderStatus.Delivered, OrderStatus.Received)]
    public void UpdateStatus_BackwardsOrSame_ThrowsAndDoesNotPersist(OrderStatus current, OrderStatus requested)
    {
        var order = CreateOrder();
        order.Status = current;

        Assert.Throws<InvalidOperationException>(() => order.UpdateStatus(requested));
        Assert.Empty(_orderRepository.StatusUpdates);
    }

    [Fact]
    public void UpdateStatus_RepositoryRejects_ThrowsAndDoesNotNotify()
    {
        _orderRepository.UpdateOrderStatusResult = false;
        var order = CreateOrder();
        var observer = new RecordingObserver();
        order.AttachObserver(observer);

        Assert.Throws<InvalidOperationException>(() => order.UpdateStatus(OrderStatus.Preparing));
        Assert.Equal(OrderStatus.Received, order.Status);
        Assert.Empty(observer.ReceivedStatuses);
    }

    [Fact]
    public void DetachObserver_StopsNotifications()
    {
        var order = CreateOrder();
        var observer = new RecordingObserver();
        order.AttachObserver(observer);
        order.DetachObserver(observer);

        order.UpdateStatus(OrderStatus.Preparing);

        Assert.Empty(observer.ReceivedStatuses);
    }

    [Fact]
    public void AttachObserver_SameObserverTwice_IsNotifiedOnce()
    {
        var order = CreateOrder();
        var observer = new RecordingObserver();
        order.AttachObserver(observer);
        order.AttachObserver(observer);

        order.NotifyObservers();

        Assert.Single(observer.ReceivedStatuses);
    }
}
