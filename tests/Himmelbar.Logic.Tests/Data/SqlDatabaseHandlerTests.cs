using Himmelbar.Api.Data;
using Himmelbar.Logic.Models;
using Himmelbar.Shared.Enums;
using Microsoft.Data.Sqlite;

namespace Himmelbar.Logic.Tests.Data;

/// <summary>
/// Integration tests of SqlDatabaseHandler against a real SQLite database file with the seed data.
/// Each test gets its own new database, which is deleted afterwards.
/// </summary>
public sealed class SqlDatabaseHandlerTests : IDisposable
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"himmelbar-test-{Guid.NewGuid():N}.db");
    private readonly SqlDatabaseHandler _database;

    public SqlDatabaseHandlerTests()
    {
        _database = new SqlDatabaseHandler($"Data Source={_databasePath}");
        DatabaseInitializer.Initialize(_database);
    }

    public void Dispose()
    {
        // Close pooled connections so the files can be deleted.
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _databasePath, _databasePath + "-wal", _databasePath + "-shm" })
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }

    private Guest CreateGuest(string phoneNumber = "+4512345678")
    {
        var guest = new Guest(_database, _database);
        guest.VerifyAge(true);
        Assert.True(guest.CreateProfile("Test Gæst", phoneNumber));
        return guest;
    }

    private Product GetProduct(string name) => _database.GetAllProducts().Single(product => product.Name == name);

    private Order CreateOrder(Guest guest, string qrCode = "terrace-04") => new(_database, _database)
    {
        GuestId = guest.Id,
        Table = _database.GetTableByQrCode(qrCode)
    };

    [Fact]
    public void Initialize_CreatesSeedData()
    {
        Assert.Equal(25, _database.GetAllTables().Count);
        Assert.NotNull(_database.GetTableByQrCode("terrace-04"));
        Assert.NotEmpty(_database.GetAllProducts().OfType<Cocktail>());
        Assert.NotEmpty(_database.GetAllProducts().OfType<UnitItem>());
        Assert.All(_database.GetAllProducts().OfType<Cocktail>(), cocktail => Assert.NotNull(cocktail.Recipe));
    }

    [Fact]
    public void Initialize_RunTwice_DoesNotDuplicateData()
    {
        var productCount = _database.GetAllProducts().Count;

        DatabaseInitializer.Initialize(_database);

        Assert.Equal(productCount, _database.GetAllProducts().Count);
    }

    [Fact]
    public void Guest_CreateProfile_CanBeFoundByPhone_AndDuplicateIsRejected()
    {
        var guest = CreateGuest();

        var found = _database.GetGuestByPhone("+4512345678");
        Assert.NotNull(found);
        Assert.Equal(guest.Id, found.Id);
        Assert.True(found.IsAgeVerified);

        var duplicate = new Guest(_database, _database);
        duplicate.VerifyAge(true);
        Assert.False(duplicate.CreateProfile("En anden", "+4512345678"));
    }

    [Fact]
    public void SubmitOrder_DeductsIngredientsAndUnitItems()
    {
        var guest = CreateGuest();
        var mojito = (Cocktail)GetProduct("Mojito");
        var pilsner = (UnitItem)GetProduct("Pilsner");
        var rumBefore = mojito.Recipe!.RecipeLines.Single(line => line.Ingredient.Name == "Hvid rom").Ingredient;

        var order = CreateOrder(guest);
        order.AddOrderLine(mojito, 2, barNote: "Ekstra is");
        order.AddOrderLine(pilsner, 3);

        Assert.True(order.SubmitOrder());

        var rumAfter = _database.GetIngredientById(rumBefore.Id)!;
        Assert.Equal(rumBefore.StockQuantity - 10, rumAfter.StockQuantity); // 2 × 5 cl
        Assert.Equal(pilsner.StockQuantity - 3, ((UnitItem)GetProduct("Pilsner")).StockQuantity);

        var saved = _database.GetOrderById(order.Id)!;
        Assert.Equal("100", saved.OrderNumber);
        Assert.Equal(204, saved.Table!.TableNumber); // terrace-04 is table 204
        Assert.Equal(2, saved.OrderLines.Count);
        Assert.Equal("Ekstra is", saved.OrderLines[0].BarNote);
        Assert.True(saved.IsIdCheckRequired);
        Assert.Equal(OrderStatus.Received, saved.Status);
    }

    [Fact]
    public void SubmitOrder_InsufficientStock_RollsBackEverything()
    {
        var guest = CreateGuest();
        var oldFashioned = GetProduct("Old Fashioned"); // Bourbon in the seed data is enough for 3
        var pilsner = (UnitItem)GetProduct("Pilsner");

        var order = CreateOrder(guest);
        order.AddOrderLine(pilsner, 2);
        order.AddOrderLine(oldFashioned, 4);

        Assert.False(order.SubmitOrder());

        // Neither the beer nor the bourbon was deducted, and the order was deleted again.
        Assert.Equal(pilsner.StockQuantity, ((UnitItem)GetProduct("Pilsner")).StockQuantity);
        Assert.True(GetProduct("Old Fashioned").IsAvailable(3));
        Assert.Empty(_database.GetOrdersByGuest(guest.Id));
    }

    [Fact]
    public async Task SubmitOrder_ConcurrentOrdersForTheLastUnits_NeverOversells()
    {
        // FURPS+ Reliability: "to borde ikke kan bestille den sidste enhed af en ingrediens samtidig".
        // Bourbon is enough for exactly 3 Old Fashioned. 12 guests order one each at the same time.
        var guests = Enumerable.Range(0, 12).Select(i => CreateGuest($"+45100000{i:00}")).ToList();
        var oldFashioned = GetProduct("Old Fashioned");

        var results = await Task.WhenAll(guests.Select(guest => Task.Run(() =>
        {
            var order = CreateOrder(guest);
            order.AddOrderLine(oldFashioned, 1);
            return order.SubmitOrder();
        })));

        Assert.Equal(3, results.Count(success => success));
        Assert.False(GetProduct("Old Fashioned").IsAvailable(1));

        var bourbon = ((Cocktail)GetProduct("Old Fashioned")).Recipe!.RecipeLines.Single(line => line.Ingredient.Name == "Bourbon").Ingredient;
        Assert.Equal(0, bourbon.StockQuantity);

        // Only the successful orders remain in the database.
        Assert.Equal(3, guests.Sum(guest => _database.GetOrdersByGuest(guest.Id).Count));
    }

    [Fact]
    public void UpdateOrderStatus_OnlyMovesForward()
    {
        var guest = CreateGuest();
        var order = CreateOrder(guest);
        order.AddOrderLine(GetProduct("Chips"), 1);
        order.SubmitOrder();

        Assert.True(_database.UpdateOrderStatus(order.Id, OrderStatus.Ready));
        Assert.False(_database.UpdateOrderStatus(order.Id, OrderStatus.Preparing));
        Assert.False(_database.UpdateOrderStatus(order.Id, OrderStatus.Ready));
        Assert.Equal(OrderStatus.Ready, _database.GetOrderById(order.Id)!.Status);
    }

    [Fact]
    public void GetActiveOrders_ExcludesDeliveredOrders()
    {
        var guest = CreateGuest();
        var first = CreateOrder(guest);
        first.AddOrderLine(GetProduct("Chips"), 1);
        first.SubmitOrder();
        var second = CreateOrder(guest, "indoor-01");
        second.AddOrderLine(GetProduct("Oliven"), 1);
        second.SubmitOrder();

        _database.GetOrderById(first.Id)!.UpdateStatus(OrderStatus.Delivered);

        Assert.Equal(new[] { second.Id }, _database.GetActiveOrders().Select(order => order.Id));
        Assert.Equal(new[] { second.Id }, _database.GetTableByQrCode("indoor-01")!.GetActiveOrders().Select(order => order.Id));
    }

    [Fact]
    public void DeleteGuestData_RemovesGuestAndAllTheirOrders()
    {
        var guest = CreateGuest();
        var otherGuest = CreateGuest("+4587654321");

        var order = CreateOrder(guest);
        order.AddOrderLine(GetProduct("Chips"), 1);
        order.SubmitOrder();
        var otherOrder = CreateOrder(otherGuest);
        otherOrder.AddOrderLine(GetProduct("Chips"), 1);
        otherOrder.SubmitOrder();

        Assert.True(guest.DeleteProfile());

        Assert.Null(_database.GetGuestByPhone("+4512345678"));
        Assert.Null(_database.GetOrderById(order.Id));
        Assert.NotNull(_database.GetOrderById(otherOrder.Id)); // other guests are untouched
    }

    [Fact]
    public void CheckStockAvailability_ReflectsCurrentStock()
    {
        var oldFashioned = GetProduct("Old Fashioned");

        Assert.True(_database.CheckStockAvailability(oldFashioned.Id, 3));
        Assert.False(_database.CheckStockAvailability(oldFashioned.Id, 4));
        Assert.False(_database.CheckStockAvailability(oldFashioned.Id, 0));
        Assert.False(_database.CheckStockAvailability(-1, 1));
    }

    [Fact]
    public void GetRecipeByCocktailId_ReturnsRecipeWithIngredients()
    {
        var mojito = GetProduct("Mojito");

        var recipe = _database.GetRecipeByCocktailId(mojito.Id);

        Assert.NotNull(recipe);
        Assert.Contains(recipe.RecipeLines, line => line.Ingredient.Name == "Frisk mynte");
        Assert.Null(_database.GetRecipeByCocktailId(GetProduct("Pilsner").Id));
    }

    [Fact]
    public void UpdateUnitItemStock_SetsStock_AndRejectsNegative()
    {
        var chips = GetProduct("Chips");

        Assert.True(_database.UpdateUnitItemStock(chips.Id, 7));
        Assert.Equal(7, ((UnitItem)GetProduct("Chips")).StockQuantity);
        Assert.False(_database.UpdateUnitItemStock(chips.Id, -1));
    }

    [Fact]
    public void GetStaffById_ReturnsSeededStaff()
    {
        var owner = _database.GetStaffById(1);

        Assert.NotNull(owner);
        Assert.Equal(StaffRole.Owner, owner.Role);
        Assert.Null(_database.GetStaffById(999));
    }
}
