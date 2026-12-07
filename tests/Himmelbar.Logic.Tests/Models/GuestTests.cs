using Himmelbar.Logic.Models;
using Himmelbar.Logic.Tests.Fakes;

namespace Himmelbar.Logic.Tests.Models;

/// <summary>Tests of Guest: profile creation (sequence diagram 1), age confirmation and GDPR deletion.</summary>
public class GuestTests
{
    private readonly FakeUserRepository _userRepository = new();
    private readonly FakeOrderRepository _orderRepository = new();

    private Guest CreateGuest() => new(_userRepository, _orderRepository);

    [Fact]
    public void CreateProfile_AgeVerified_SavesGuest()
    {
        var guest = CreateGuest();
        guest.VerifyAge(true);

        var created = guest.CreateProfile("  Anna  ", "+4512345678");

        Assert.True(created);
        Assert.Equal("Anna", guest.Name);
        Assert.Equal(1, guest.Id);
        Assert.Single(_userRepository.SavedGuests);
    }

    [Fact]
    public void CreateProfile_AgeNotVerified_ReturnsFalseAndSavesNothing()
    {
        var guest = CreateGuest();
        guest.VerifyAge(false);

        Assert.False(guest.CreateProfile("Anna", "+4512345678"));
        Assert.Empty(_userRepository.SavedGuests);
    }

    [Fact]
    public void CreateProfile_PhoneAlreadyRegistered_ReturnsFalse()
    {
        var existing = CreateGuest();
        existing.VerifyAge(true);
        existing.CreateProfile("Anna", "+4512345678");

        var duplicate = CreateGuest();
        duplicate.VerifyAge(true);

        Assert.False(duplicate.CreateProfile("Bo", "+4512345678"));
        Assert.Single(_userRepository.SavedGuests);
    }

    [Theory]
    [InlineData("12345678")]      // missing +45
    [InlineData("+451234567")]    // 7 digits
    [InlineData("+45123456789")]  // 9 digits
    [InlineData("+4612345678")]   // not a Danish number
    [InlineData("+45 1234567")]   // contains a space
    public void CreateProfile_InvalidPhoneNumber_ReturnsFalse(string phoneNumber)
    {
        var guest = CreateGuest();
        guest.VerifyAge(true);

        Assert.False(guest.CreateProfile("Anna", phoneNumber));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateProfile_MissingName_ReturnsFalse(string name)
    {
        var guest = CreateGuest();
        guest.VerifyAge(true);

        Assert.False(guest.CreateProfile(name, "+4512345678"));
    }

    [Fact]
    public void DeleteProfile_DeletesGuestDataThroughRepository()
    {
        var guest = CreateGuest();
        guest.VerifyAge(true);
        guest.CreateProfile("Anna", "+4512345678");

        Assert.True(guest.DeleteProfile());
        Assert.Equal(new[] { guest.Id }, _userRepository.DeletedGuestIds);
        Assert.Null(_userRepository.GetGuestByPhone("+4512345678"));
    }

    [Fact]
    public void GetOrderHistory_ReturnsOnlyTheGuestsOwnOrders()
    {
        var guest = CreateGuest();
        guest.Id = 1;
        var stock = new FakeStockRepository();
        _orderRepository.Orders.Add(new Order(_orderRepository, stock) { Id = 1, GuestId = 1 });
        _orderRepository.Orders.Add(new Order(_orderRepository, stock) { Id = 2, GuestId = 2 });

        var history = guest.GetOrderHistory();

        Assert.Equal(new[] { 1 }, history.Select(order => order.Id));
    }
}
