using Himmelbar.Logic.Models;
using Himmelbar.Logic.Tests.Fakes;
using Himmelbar.Shared.Enums;

namespace Himmelbar.Logic.Tests.Models;

/// <summary>Tests of the role rules and the "handles" association (Should Have "Brugere og roller").</summary>
public class StaffRoleTests
{
    [Theory]
    [InlineData(StaffRole.Owner, true)]
    [InlineData(StaffRole.Bartender, false)]
    [InlineData(StaffRole.Kitchen, false)]
    public void OnlyTheOwner_CanManageMenuAndStaff(StaffRole role, bool expected)
    {
        var staff = new Staff { Role = role };

        Assert.Equal(expected, staff.CanManageMenu());
        Assert.Equal(expected, staff.CanManageStaff());
    }

    [Theory]
    [InlineData(StaffRole.Owner)]
    [InlineData(StaffRole.Bartender)]
    [InlineData(StaffRole.Kitchen)]
    public void EveryRole_CanHandleOrdersAndAdjustStock(StaffRole role)
    {
        var staff = new Staff { Role = role };

        Assert.True(staff.CanHandleOrders());
        Assert.True(staff.CanAdjustStock());
    }

    [Fact]
    public void UpdateOrderStatus_MakesTheStaffMemberHandleTheOrder()
    {
        var orderRepository = new FakeOrderRepository();
        var order = new Order(orderRepository, new FakeStockRepository()) { Id = 5 };
        var bartender = new Staff { Id = 2, Role = StaffRole.Bartender };

        bartender.UpdateOrderStatus(order, OrderStatus.Ready);

        Assert.Equal(2, order.StaffId);
        // The staff id is passed to the repository, so the "handles" association is saved.
        Assert.Equal(new int?[] { 2 }, orderRepository.StaffIds);
    }

    [Fact]
    public void UpdateOrderStatus_Rejected_KeepsThePreviousStaffMember()
    {
        var orderRepository = new FakeOrderRepository();
        var order = new Order(orderRepository, new FakeStockRepository()) { Id = 5, Status = OrderStatus.Ready, StaffId = 1 };
        var bartender = new Staff { Id = 2, Role = StaffRole.Bartender };

        Assert.Throws<InvalidOperationException>(() => bartender.UpdateOrderStatus(order, OrderStatus.Preparing));
        Assert.Equal(1, order.StaffId);
    }

    [Fact]
    public void Ingredient_IsBelowMinimum_AtOrBelowThreshold()
    {
        var lime = new Ingredient { StockQuantity = 50, MinimumThreshold = 50 };
        Assert.True(lime.IsBelowMinimum);

        lime.AddStock(1);
        Assert.False(lime.IsBelowMinimum);
    }

    [Fact]
    public void UnitItem_IsBelowMinimum_AtOrBelowThreshold()
    {
        var beer = TestProducts.Beer(stock: 12);
        beer.MinimumThreshold = 12;
        Assert.True(beer.IsBelowMinimum);

        beer.MinimumThreshold = 11;
        Assert.False(beer.IsBelowMinimum);
    }
}
