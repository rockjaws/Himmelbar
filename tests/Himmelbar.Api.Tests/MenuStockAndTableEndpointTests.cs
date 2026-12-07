using System.Net;
using System.Net.Http.Json;
using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Enums;

namespace Himmelbar.Api.Tests;

/// <summary>
/// Endpoint tests of the table list (table picker), the owner's menu administration ("Menukort og priser")
/// and manual stock adjustment ("Manuel lagerregulering").
/// </summary>
public sealed class MenuStockAndTableEndpointTests : IDisposable
{
    private readonly HimmelbarApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private static SaveProductRequest Cocktail(string name, int ingredientId, bool isActive = true) => new(
        name, "Husets nye cocktail", 105m, ProductCategory.Cocktail, true, isActive,
        "Coupe", 3, "Ryst og si.", [new RecipeLineRequest(ingredientId, 5)], null, null);

    // ----- Table picker -----

    [Fact]
    public async Task Tables_ArePublic_SoGuestsCanPickFromAList()
    {
        var tables = await _factory.CreateClient().GetFromJsonAsync<List<TableDto>>("api/tables");

        Assert.Equal(25, tables!.Count);
        Assert.Equal(10, tables.Count(table => table.Area == TableArea.Indoor));
        Assert.Equal(15, tables.Count(table => table.Area == TableArea.Rooftop));
    }

    [Fact]
    public async Task PickedTable_CanBeOrderedTo_LikeAScannedQrCode()
    {
        var guest = await _factory.CreateGuestAsync("+4570000010");
        var table = (await guest.GetFromJsonAsync<List<TableDto>>("api/tables"))!.Single(t => t.TableNumber == 212);

        var response = await guest.PostAsJsonAsync("api/orders", new PlaceOrderRequest(table.QrCode, [new OrderLineRequest(1, 1)]));
        var order = await response.Content.ReadFromJsonAsync<OrderDto>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(212, order!.TableNumber);
        Assert.Equal(TableArea.Rooftop, order.TableArea);
    }

    // ----- Menukort og priser -----

    [Fact]
    public async Task Owner_CreatesCocktail_ThatGuestsCanSeeAndOrder()
    {
        var owner = await _factory.LoginStaffAsync(HimmelbarApiFactory.OwnerPhone);
        var gin = (await owner.GetFromJsonAsync<StockOverviewDto>("api/stock"))!.Ingredients.Single(i => i.Name == "Gin");

        var created = await owner.PostAsJsonAsync("api/menu/products", Cocktail("Gin Fizz", gin.Id));
        var product = await created.Content.ReadFromJsonAsync<AdminProductDto>();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("Gin", Assert.Single(product!.RecipeLines).IngredientName);

        var guest = await _factory.CreateGuestAsync("+4570000011");
        var menu = await guest.GetFromJsonAsync<List<ProductDto>>("api/products");
        Assert.Contains(menu!, p => p.Name == "Gin Fizz" && p.IsAvailable && p.Ingredients.Contains("Gin"));

        var order = await guest.PostAsJsonAsync("api/orders", new PlaceOrderRequest("indoor-02", [new OrderLineRequest(product.Id, 2)]));
        Assert.Equal(HttpStatusCode.Created, order.StatusCode);

        // The new recipe deducted 2 × 5 cl gin.
        var ginAfter = (await owner.GetFromJsonAsync<StockOverviewDto>("api/stock"))!.Ingredients.Single(i => i.Name == "Gin");
        Assert.Equal(gin.StockQuantity - 10, ginAfter.StockQuantity);
    }

    [Fact]
    public async Task Owner_ChangesPrice_GuestsSeeTheNewPrice()
    {
        var owner = await _factory.LoginStaffAsync(HimmelbarApiFactory.OwnerPhone);
        var chips = (await owner.GetFromJsonAsync<List<AdminProductDto>>("api/menu/products"))!.Single(p => p.Name == "Chips");

        var update = await owner.PutAsJsonAsync($"api/menu/products/{chips.Id}", new SaveProductRequest(
            chips.Name, chips.Description, 35m, chips.Category, chips.ContainsAlcohol, true, null, null, null, null, null, 15));

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var menu = await _factory.CreateClient().GetFromJsonAsync<List<ProductDto>>("api/products");
        Assert.Equal(35m, menu!.Single(p => p.Name == "Chips").Price);
    }

    [Fact]
    public async Task Owner_HidesProduct_GuestsCanNeitherSeeNorOrderIt()
    {
        var owner = await _factory.LoginStaffAsync(HimmelbarApiFactory.OwnerPhone);
        var chips = (await owner.GetFromJsonAsync<List<AdminProductDto>>("api/menu/products"))!.Single(p => p.Name == "Chips");

        var hide = await owner.PutAsJsonAsync($"api/menu/products/{chips.Id}/active", new SetProductActiveRequest(false));
        Assert.Equal(HttpStatusCode.OK, hide.StatusCode);

        var guest = await _factory.CreateGuestAsync("+4570000012");
        var menu = await guest.GetFromJsonAsync<List<ProductDto>>("api/products");
        Assert.DoesNotContain(menu!, p => p.Id == chips.Id);

        var order = await guest.PostAsJsonAsync("api/orders", new PlaceOrderRequest("indoor-01", [new OrderLineRequest(chips.Id, 1)]));
        Assert.Equal(HttpStatusCode.BadRequest, order.StatusCode);

        // The owner still sees it (hidden, not deleted).
        var adminMenu = await owner.GetFromJsonAsync<List<AdminProductDto>>("api/menu/products");
        Assert.False(adminMenu!.Single(p => p.Id == chips.Id).IsActive);
    }

    [Fact]
    public async Task Owner_CannotTurnACocktailIntoAUnitItem()
    {
        var owner = await _factory.LoginStaffAsync(HimmelbarApiFactory.OwnerPhone);
        var mojito = (await owner.GetFromJsonAsync<List<AdminProductDto>>("api/menu/products"))!.Single(p => p.Name == "Mojito");

        var response = await owner.PutAsJsonAsync($"api/menu/products/{mojito.Id}", new SaveProductRequest(
            "Mojito", "", 95m, ProductCategory.Beer, true, true, null, null, null, null, null, 0));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Owner_CocktailWithoutRecipe_IsRejected()
    {
        var owner = await _factory.LoginStaffAsync(HimmelbarApiFactory.OwnerPhone);

        var response = await owner.PostAsJsonAsync("api/menu/products", new SaveProductRequest(
            "Tom", "", 90m, ProductCategory.Cocktail, true, true, "Coupe", 2, null, [], null, null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ----- Manuel lagerregulering -----

    [Fact]
    public async Task Bartender_RegistersDeliveryWasteAndCount()
    {
        var jonas = await _factory.LoginStaffAsync(HimmelbarApiFactory.BartenderPhone);
        var bourbon = (await jonas.GetFromJsonAsync<StockOverviewDto>("api/stock"))!.Ingredients.Single(i => i.Name == "Bourbon");
        Assert.True(bourbon.IsLow); // 18 cl with a minimum of 70 cl

        var delivery = await jonas.PostAsJsonAsync($"api/stock/ingredients/{bourbon.Id}/adjust", new StockAdjustmentRequest(StockAdjustmentType.Delivery, 70));
        var afterDelivery = await delivery.Content.ReadFromJsonAsync<IngredientStockDto>();
        Assert.Equal(88, afterDelivery!.StockQuantity);
        Assert.False(afterDelivery.IsLow);

        var waste = await jonas.PostAsJsonAsync($"api/stock/ingredients/{bourbon.Id}/adjust", new StockAdjustmentRequest(StockAdjustmentType.Waste, 3));
        Assert.Equal(85, (await waste.Content.ReadFromJsonAsync<IngredientStockDto>())!.StockQuantity);

        var count = await jonas.PostAsJsonAsync($"api/stock/ingredients/{bourbon.Id}/adjust", new StockAdjustmentRequest(StockAdjustmentType.Count, 80));
        Assert.Equal(80, (await count.Content.ReadFromJsonAsync<IngredientStockDto>())!.StockQuantity);
    }

    [Fact]
    public async Task Waste_MoreThanInStock_IsRejected()
    {
        var jonas = await _factory.LoginStaffAsync(HimmelbarApiFactory.BartenderPhone);
        var stock = (await jonas.GetFromJsonAsync<StockOverviewDto>("api/stock"))!;
        var bourbon = stock.Ingredients.Single(i => i.Name == "Bourbon");
        var chips = stock.UnitItems.Single(i => i.Name == "Chips");

        var ingredientWaste = await jonas.PostAsJsonAsync($"api/stock/ingredients/{bourbon.Id}/adjust", new StockAdjustmentRequest(StockAdjustmentType.Waste, 100));
        var unitWaste = await jonas.PostAsJsonAsync($"api/stock/unit-items/{chips.ProductId}/adjust", new StockAdjustmentRequest(StockAdjustmentType.Waste, 1000));

        Assert.Equal(HttpStatusCode.Conflict, ingredientWaste.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, unitWaste.StatusCode);
    }

    [Fact]
    public async Task UnitItems_AreAdjustedInWholePieces()
    {
        var ali = await _factory.LoginStaffAsync(HimmelbarApiFactory.KitchenPhone);
        var chips = (await ali.GetFromJsonAsync<StockOverviewDto>("api/stock"))!.UnitItems.Single(i => i.Name == "Chips");

        var half = await ali.PostAsJsonAsync($"api/stock/unit-items/{chips.ProductId}/adjust", new StockAdjustmentRequest(StockAdjustmentType.Delivery, 1.5m));
        Assert.Equal(HttpStatusCode.BadRequest, half.StatusCode);

        var delivery = await ali.PostAsJsonAsync($"api/stock/unit-items/{chips.ProductId}/adjust", new StockAdjustmentRequest(StockAdjustmentType.Delivery, 24));
        Assert.Equal(chips.StockQuantity + 24, (await delivery.Content.ReadFromJsonAsync<UnitItemStockDto>())!.StockQuantity);
    }

    [Fact]
    public async Task Owner_AddsIngredient_ThatCanBeUsedInARecipe()
    {
        var owner = await _factory.LoginStaffAsync(HimmelbarApiFactory.OwnerPhone);

        var created = await owner.PostAsJsonAsync("api/stock/ingredients", new CreateIngredientRequest("Passionsfrugtsirup", "cl", 100, 20));
        var ingredient = await created.Content.ReadFromJsonAsync<IngredientStockDto>();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var duplicate = await owner.PostAsJsonAsync("api/stock/ingredients", new CreateIngredientRequest("Passionsfrugtsirup", "cl", 1, 1));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var cocktail = await owner.PostAsJsonAsync("api/menu/products", Cocktail("Pornstar Martini", ingredient!.Id));
        Assert.Equal(HttpStatusCode.Created, cocktail.StatusCode);
    }
}
