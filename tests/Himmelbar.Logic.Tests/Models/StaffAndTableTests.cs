using Himmelbar.Logic.Models;
using Himmelbar.Logic.Tests.Fakes;
using Himmelbar.Shared.Enums;

namespace Himmelbar.Logic.Tests.Models;

/// <summary>Tests of Staff and Table.</summary>
public class StaffAndTableTests
{
    [Fact]
    public void Staff_UpdateOrderStatus_UpdatesTheOrder()
    {
        var orderRepository = new FakeOrderRepository();
        var order = new Order(orderRepository, new FakeStockRepository()) { Id = 3 };
        var bartender = new Staff { Id = 1, Name = "Jonas", Role = StaffRole.Bartender };

        bartender.UpdateOrderStatus(order, OrderStatus.Preparing);

        Assert.Equal(OrderStatus.Preparing, order.Status);
        Assert.Equal(new[] { (3, OrderStatus.Preparing) }, orderRepository.StatusUpdates);
    }

    [Fact]
    public void Staff_AdjustStock_PositiveIsDeliveryNegativeIsWaste()
    {
        var staff = new Staff();
        var lime = TestProducts.Ingredient("Limesaft", 10);

        staff.AdjustStock(lime, 20);
        staff.AdjustStock(lime, -5);

        Assert.Equal(25, lime.StockQuantity);
    }

    [Fact]
    public void Staff_AdjustStock_BelowZero_Throws()
    {
        var staff = new Staff();
        var lime = TestProducts.Ingredient("Limesaft", 2);

        Assert.Throws<InvalidOperationException>(() => staff.AdjustStock(lime, -5));
        Assert.Equal(2, lime.StockQuantity);
    }

    [Fact]
    public void Table_GetActiveOrders_ReturnsOnlyThisTablesOrders()
    {
        var orderRepository = new FakeOrderRepository();
        var stock = new FakeStockRepository();
        var table = new Table(orderRepository) { Id = 1, TableNumber = 101 };
        var otherTable = new Table(orderRepository) { Id = 2, TableNumber = 102 };
        orderRepository.Orders.Add(new Order(orderRepository, stock) { Id = 1, Table = table });
        orderRepository.Orders.Add(new Order(orderRepository, stock) { Id = 2, Table = otherTable });
        orderRepository.Orders.Add(new Order(orderRepository, stock) { Id = 3, Table = table, Status = OrderStatus.Delivered });

        var active = table.GetActiveOrders();

        Assert.Equal(new[] { 1 }, active.Select(order => order.Id));
    }

    [Fact]
    public void Table_SetOpenStatus_ChangesIsOpen()
    {
        var table = new Table(new FakeOrderRepository());

        table.SetOpenStatus(false);

        Assert.False(table.IsOpen);
    }
}
