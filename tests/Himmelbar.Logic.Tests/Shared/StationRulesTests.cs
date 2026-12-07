using Himmelbar.Shared.Enums;
using Himmelbar.Shared.Security;

namespace Himmelbar.Logic.Tests.Shared;

/// <summary>Tests of the shared rules used by both the API and the staff app.</summary>
public class StationRulesTests
{
    [Theory]
    [InlineData(ProductCategory.Cocktail, Station.Bar)]
    [InlineData(ProductCategory.Mocktail, Station.Bar)]
    [InlineData(ProductCategory.Beer, Station.Bar)]
    [InlineData(ProductCategory.Wine, Station.Bar)]
    [InlineData(ProductCategory.Snack, Station.Kitchen)]
    public void For_Category_ReturnsTheStationThatPreparesIt(ProductCategory category, Station expected)
    {
        Assert.Equal(expected, StationRules.For(category));
    }

    [Fact]
    public void DefaultFor_Role_StartsEachRoleOnItsOwnStation()
    {
        Assert.Equal(Station.Bar, StationRules.DefaultFor(StaffRole.Bartender));
        Assert.Equal(Station.Kitchen, StationRules.DefaultFor(StaffRole.Kitchen));
        Assert.Null(StationRules.DefaultFor(StaffRole.Owner)); // the owner sees everything
    }

    [Fact]
    public void StaffPermissions_MatchTheReport()
    {
        // "Brugere og roller": everyone handles orders and stock, only the owner changes prices and staff.
        foreach (var role in Enum.GetValues<StaffRole>())
        {
            Assert.True(StaffPermissions.CanHandleOrders(role));
            Assert.True(StaffPermissions.CanAdjustStock(role));
            Assert.Equal(role == StaffRole.Owner, StaffPermissions.CanManageMenu(role));
            Assert.Equal(role == StaffRole.Owner, StaffPermissions.CanManageStaff(role));
        }
    }
}
