using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Himmelbar.Api.Data;
using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace Himmelbar.Api.Tests;

/// <summary>Endpoint tests of staff login and roles (Should Have "Brugere og roller").</summary>
public sealed class StaffAndRoleEndpointTests : IDisposable
{
    private readonly HimmelbarApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task StaffLogin_WithoutStaffKey_IsForbidden()
    {
        // A guest's browser does not have the staff app's key, so it cannot even request a staff code.
        var response = await _factory.CreateClient().PostAsJsonAsync("api/staff/login-code", new RequestLoginCodeRequest(HimmelbarApiFactory.OwnerPhone));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task StaffLogin_UnknownNumber_IsNotFound()
    {
        var response = await _factory.CreateStaffAppClient().PostAsJsonAsync("api/staff/login-code", new RequestLoginCodeRequest("+4598765432"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task StaffLogin_ReturnsTheStaffMembersRole()
    {
        var owner = await _factory.LoginStaffAsync(HimmelbarApiFactory.OwnerPhone);

        var me = await owner.GetFromJsonAsync<StaffDto>("api/staff/me");

        Assert.Equal("Maja", me!.Name);
        Assert.Equal(StaffRole.Owner, me.Role);
    }

    [Fact]
    public async Task StaffEndpoints_WithoutLogin_AreUnauthorized()
    {
        var response = await _factory.CreateStaffAppClient().GetAsync("api/orders/active");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GuestToken_CannotBeUsedAsStaffToken()
    {
        var guest = await _factory.CreateGuestAsync("+4570000001");
        var client = _factory.CreateStaffAppClient();
        client.DefaultRequestHeaders.Authorization = guest.DefaultRequestHeaders.Authorization;

        var response = await client.GetAsync("api/orders/active");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(HimmelbarApiFactory.BartenderPhone)]
    [InlineData(HimmelbarApiFactory.KitchenPhone)]
    public async Task BartenderAndKitchen_CanHandleOrdersAndStock_ButNotMenuOrStaff(string phoneNumber)
    {
        var staff = await _factory.LoginStaffAsync(phoneNumber);

        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync("api/orders/active")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync("api/stock")).StatusCode);

        // "kan ikke ændre priser": menu, prices and staff are for the owner only.
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("api/menu/products")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.PutAsJsonAsync("api/menu/products/1/active", new SetProductActiveRequest(false))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("api/staff")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.PostAsJsonAsync("api/stock/ingredients", new CreateIngredientRequest("Mango", "cl", 10, 1))).StatusCode);
    }

    [Fact]
    public async Task Owner_CreatesStaff_WhoCanThenLogIn()
    {
        var owner = await _factory.LoginStaffAsync(HimmelbarApiFactory.OwnerPhone);

        var created = await owner.PostAsJsonAsync("api/staff", new CreateStaffRequest("Emil", "+4555555555", StaffRole.Kitchen));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var duplicate = await owner.PostAsJsonAsync("api/staff", new CreateStaffRequest("Kopi", "+4555555555", StaffRole.Kitchen));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var emil = await _factory.LoginStaffAsync("+4555555555");
        var me = await emil.GetFromJsonAsync<StaffDto>("api/staff/me");
        Assert.Equal(StaffRole.Kitchen, me!.Role);
    }

    [Fact]
    public async Task Owner_ChangesRole_AndItTakesEffectImmediately()
    {
        var owner = await _factory.LoginStaffAsync(HimmelbarApiFactory.OwnerPhone);
        var jonas = await _factory.LoginStaffAsync(HimmelbarApiFactory.BartenderPhone);
        var jonasId = (await jonas.GetFromJsonAsync<StaffDto>("api/staff/me"))!.Id;

        Assert.Equal(HttpStatusCode.Forbidden, (await jonas.GetAsync("api/menu/products")).StatusCode);

        var changed = await owner.PutAsJsonAsync($"api/staff/{jonasId}/role", new UpdateStaffRoleRequest(StaffRole.Owner));
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);

        // Jonas' existing token now has the owner's rights, because the role is read fresh on every request.
        Assert.Equal(HttpStatusCode.OK, (await jonas.GetAsync("api/menu/products")).StatusCode);
    }

    [Fact]
    public async Task Owner_CannotRemoveTheLastOwner_OrDeleteThemselves()
    {
        var owner = await _factory.LoginStaffAsync(HimmelbarApiFactory.OwnerPhone);
        var ownerId = (await owner.GetFromJsonAsync<StaffDto>("api/staff/me"))!.Id;

        var demote = await owner.PutAsJsonAsync($"api/staff/{ownerId}/role", new UpdateStaffRoleRequest(StaffRole.Bartender));
        Assert.Equal(HttpStatusCode.Conflict, demote.StatusCode);

        var deleteSelf = await owner.DeleteAsync($"api/staff/{ownerId}");
        Assert.Equal(HttpStatusCode.Conflict, deleteSelf.StatusCode);
    }

    [Fact]
    public async Task DeletedStaff_CanNoLongerUseTheirToken()
    {
        var owner = await _factory.LoginStaffAsync(HimmelbarApiFactory.OwnerPhone);
        var ali = await _factory.LoginStaffAsync(HimmelbarApiFactory.KitchenPhone);
        var aliId = (await ali.GetFromJsonAsync<StaffDto>("api/staff/me"))!.Id;

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"api/staff/{aliId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ali.GetAsync("api/orders/active")).StatusCode);
    }

    [Fact]
    public async Task StatusUpdate_RecordsWhichStaffMemberHandlesTheOrder()
    {
        var guest = await _factory.CreateGuestAsync("+4570000002");
        var placed = await guest.PostAsJsonAsync("api/orders", new PlaceOrderRequest("indoor-01", [new OrderLineRequest(1, 1)]));
        var order = await placed.Content.ReadFromJsonAsync<OrderDto>();

        var jonas = await _factory.LoginStaffAsync(HimmelbarApiFactory.BartenderPhone);
        var jonasId = (await jonas.GetFromJsonAsync<StaffDto>("api/staff/me"))!.Id;
        var update = await jonas.PutAsJsonAsync($"api/orders/{order!.Id}/status", new UpdateOrderStatusRequest(OrderStatus.Preparing));

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var database = _factory.Services.GetRequiredService<SqlDatabaseHandler>();
        Assert.Equal(jonasId, database.GetOrderById(order.Id)!.StaffId);
    }
}
