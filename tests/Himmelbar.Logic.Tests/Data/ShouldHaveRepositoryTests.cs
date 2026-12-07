using Himmelbar.Api.Data;
using Himmelbar.Logic.Models;
using Himmelbar.Shared.Enums;
using Microsoft.Data.Sqlite;

namespace Himmelbar.Logic.Tests.Data;

/// <summary>
/// Integration tests of the repository methods added for the Should Haves (staff and roles, manual stock
/// adjustment, menu and prices), against a real SQLite database with the seed data.
/// </summary>
public sealed class ShouldHaveRepositoryTests : IDisposable
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"himmelbar-test-{Guid.NewGuid():N}.db");
    private readonly SqlDatabaseHandler _database;

    public ShouldHaveRepositoryTests()
    {
        _database = new SqlDatabaseHandler($"Data Source={_databasePath}");
        DatabaseInitializer.Initialize(_database);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _databasePath, _databasePath + "-wal", _databasePath + "-shm" })
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }

    private Product GetProduct(string name) => _database.GetAllProducts().Single(product => product.Name == name);

    private Ingredient GetIngredient(string name) => _database.GetAllIngredients().Single(ingredient => ingredient.Name == name);

    private Order PlaceOrder(string productName, int quantity = 1)
    {
        var guest = new Guest(_database, _database);
        guest.VerifyAge(true);
        guest.CreateProfile("Test", $"+45{Random.Shared.Next(10000000, 99999999)}");

        var order = new Order(_database, _database) { GuestId = guest.Id, Table = _database.GetTableByQrCode("indoor-01") };
        order.AddOrderLine(GetProduct(productName), quantity);
        Assert.True(order.SubmitOrder());
        return order;
    }

    // ----- Brugere og roller -----

    [Fact]
    public void SeededStaff_HavePhoneNumbers_AndCanBeFoundByPhone()
    {
        var owner = _database.GetStaffByPhone("+4511111111");

        Assert.NotNull(owner);
        Assert.Equal("Maja", owner.Name);
        Assert.Equal(StaffRole.Owner, owner.Role);
        Assert.Equal(4, _database.GetAllStaff().Count);
    }

    [Fact]
    public void SaveStaff_DuplicatePhone_IsRejected()
    {
        var staff = new Staff { Name = "Ny", PhoneNumber = "+4599999999", Role = StaffRole.Kitchen };

        Assert.True(_database.SaveStaff(staff));
        Assert.True(staff.Id > 0);
        Assert.False(_database.SaveStaff(new Staff { Name = "Kopi", PhoneNumber = "+4599999999", Role = StaffRole.Kitchen }));
    }

    [Fact]
    public void UpdateStaffRole_ChangesRole()
    {
        var jonas = _database.GetStaffByPhone("+4522222222")!;

        Assert.True(_database.UpdateStaffRole(jonas.Id, StaffRole.Owner));
        Assert.Equal(StaffRole.Owner, _database.GetStaffById(jonas.Id)!.Role);
        Assert.False(_database.UpdateStaffRole(999, StaffRole.Owner));
    }

    [Fact]
    public void StatusUpdateByStaff_SavesWhoHandlesTheOrder()
    {
        var order = PlaceOrder("Chips");
        var sara = _database.GetStaffByPhone("+4533333333")!;

        sara.UpdateOrderStatus(_database.GetOrderById(order.Id)!, OrderStatus.Preparing);

        Assert.Equal(sara.Id, _database.GetOrderById(order.Id)!.StaffId);
    }

    [Fact]
    public void DeleteStaff_KeepsTheirOrdersButRemovesTheLink()
    {
        var order = PlaceOrder("Chips");
        var sara = _database.GetStaffByPhone("+4533333333")!;
        sara.UpdateOrderStatus(_database.GetOrderById(order.Id)!, OrderStatus.Preparing);

        Assert.True(_database.DeleteStaff(sara.Id));

        Assert.Null(_database.GetStaffById(sara.Id));
        var savedOrder = _database.GetOrderById(order.Id);
        Assert.NotNull(savedOrder);
        Assert.Null(savedOrder.StaffId);
    }

    // ----- Manuel lagerregulering -----

    [Fact]
    public void AdjustIngredientStock_AddsAndSubtracts_ButNeverBelowZero()
    {
        var bourbon = GetIngredient("Bourbon"); // 18 cl in the seed data

        Assert.True(_database.AdjustIngredientStock(bourbon.Id, 70));   // delivery
        Assert.True(_database.AdjustIngredientStock(bourbon.Id, -8));   // waste
        Assert.Equal(80, GetIngredient("Bourbon").StockQuantity);

        Assert.False(_database.AdjustIngredientStock(bourbon.Id, -81)); // more than in stock
        Assert.Equal(80, GetIngredient("Bourbon").StockQuantity);
    }

    [Fact]
    public void UpdateIngredientStock_Count_SetsTheCountedQuantity()
    {
        var lime = GetIngredient("Limesaft");

        Assert.True(_database.UpdateIngredientStock(lime.Id, 12.5m));
        Assert.Equal(12.5m, GetIngredient("Limesaft").StockQuantity);
        Assert.False(_database.UpdateIngredientStock(lime.Id, -1));
    }

    [Fact]
    public void AdjustUnitItemStock_AddsAndSubtracts_ButNeverBelowZero()
    {
        var chips = (UnitItem)GetProduct("Chips"); // 50 in the seed data

        Assert.True(_database.AdjustUnitItemStock(chips.Id, 10));
        Assert.True(_database.AdjustUnitItemStock(chips.Id, -5));
        Assert.Equal(55, ((UnitItem)GetProduct("Chips")).StockQuantity);
        Assert.False(_database.AdjustUnitItemStock(chips.Id, -56));
        Assert.False(_database.AdjustUnitItemStock(GetProduct("Mojito").Id, 1)); // not a unit item
    }

    [Fact]
    public void AdjustedStock_IsUsedByTheNextOrder()
    {
        // Bourbon is enough for 3 Old Fashioned; after a delivery of 12 cl there is enough for 5.
        Assert.False(GetProduct("Old Fashioned").IsAvailable(5));

        _database.AdjustIngredientStock(GetIngredient("Bourbon").Id, 12);

        Assert.True(_database.CheckStockAvailability(GetProduct("Old Fashioned").Id, 5));
        PlaceOrder("Old Fashioned", 5);
        Assert.Equal(0, GetIngredient("Bourbon").StockQuantity);
    }

    [Fact]
    public void SaveIngredient_DuplicateName_IsRejected()
    {
        var ingredient = new Ingredient { Name = "Passionsfrugt", Unit = "cl", StockQuantity = 100, MinimumThreshold = 20 };

        Assert.True(_database.SaveIngredient(ingredient));
        Assert.Equal(ingredient.Id, GetIngredient("Passionsfrugt").Id);
        Assert.False(_database.SaveIngredient(new Ingredient { Name = "Passionsfrugt", Unit = "cl" }));
    }

    // ----- Menukort og priser -----

    [Fact]
    public void UpdateProduct_ChangesDetails_ButNotStock()
    {
        var pilsner = (UnitItem)GetProduct("Pilsner");
        var stockBefore = pilsner.StockQuantity;
        pilsner.Price = 50m;
        pilsner.Description = "Ny beskrivelse";
        pilsner.MinimumThreshold = 30;
        pilsner.StockQuantity = 0; // must be ignored - stock is changed through the stock page

        Assert.True(_database.UpdateProduct(pilsner));

        var saved = (UnitItem)GetProduct("Pilsner");
        Assert.Equal(50m, saved.Price);
        Assert.Equal("Ny beskrivelse", saved.Description);
        Assert.Equal(30, saved.MinimumThreshold);
        Assert.Equal(stockBefore, saved.StockQuantity);
    }

    [Fact]
    public void UpdateProduct_CannotTurnACocktailIntoAUnitItem()
    {
        var mojito = GetProduct("Mojito");
        var fake = new UnitItem { Id = mojito.Id, Name = "Mojito", Category = ProductCategory.Beer, Price = 1m };

        Assert.False(_database.UpdateProduct(fake));
        Assert.IsType<Cocktail>(GetProduct("Mojito"));
        Assert.Equal(mojito.Price, GetProduct("Mojito").Price); // the whole update was rolled back
    }

    [Fact]
    public void HiddenProduct_IsNotAvailable_ButStillLoads()
    {
        var chips = GetProduct("Chips");
        chips.IsActive = false;
        _database.UpdateProduct(chips);

        var saved = GetProduct("Chips");
        Assert.False(saved.IsActive);
        Assert.False(_database.CheckStockAvailability(saved.Id, 1));
    }

    [Fact]
    public void UpdateRecipe_ReplacesTheLines()
    {
        var mojito = (Cocktail)GetProduct("Mojito");
        var recipeId = mojito.Recipe!.Id;
        var recipe = new Recipe { CocktailId = mojito.Id, Instructions = "Ny fremgangsmåde" };
        recipe.RecipeLines.Add(new RecipeLine { Ingredient = GetIngredient("Hvid rom"), Amount = 6, Unit = "cl" });
        recipe.RecipeLines.Add(new RecipeLine { Ingredient = GetIngredient("Limesaft"), Amount = 2, Unit = "cl" });

        Assert.True(_database.UpdateRecipe(recipe));

        var saved = _database.GetRecipeByCocktailId(mojito.Id)!;
        Assert.Equal(recipeId, saved.Id); // same recipe, new lines
        Assert.Equal("Ny fremgangsmåde", saved.Instructions);
        Assert.Equal(new[] { "Hvid rom", "Limesaft" }, saved.RecipeLines.Select(line => line.Ingredient.Name));
        Assert.Equal(6, saved.RecipeLines[0].Amount);
    }

    [Fact]
    public void UpdateRecipe_CreatesARecipeForACocktailWithoutOne()
    {
        var cocktail = new Cocktail { Name = "Husets special", Category = ProductCategory.Cocktail, Price = 100m, GlassType = "Coupe" };
        _database.SaveProduct(cocktail);
        Assert.False(GetProduct("Husets special").IsAvailable(1)); // no recipe yet

        var recipe = new Recipe { CocktailId = cocktail.Id };
        recipe.RecipeLines.Add(new RecipeLine { Ingredient = GetIngredient("Gin"), Amount = 4, Unit = "cl" });

        Assert.True(_database.UpdateRecipe(recipe));
        Assert.True(GetProduct("Husets special").IsAvailable(1));
    }

    // ----- Upgrade of an MVP database -----

    [Fact]
    public void Initialize_UpgradesAnMvpDatabase()
    {
        var oldPath = Path.Combine(Path.GetTempPath(), $"himmelbar-old-{Guid.NewGuid():N}.db");
        try
        {
            // The MVP schema: Staff without phoneNumber and Product without isActive.
            using (var connection = new SqliteConnection($"Data Source={oldPath}"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = """
                    CREATE TABLE Staff (id INTEGER PRIMARY KEY AUTOINCREMENT, name VARCHAR(100) NOT NULL, role VARCHAR(20) NOT NULL);
                    CREATE TABLE Product (id INTEGER PRIMARY KEY AUTOINCREMENT, name VARCHAR(100) NOT NULL, description VARCHAR(500) NOT NULL DEFAULT '',
                        price DECIMAL(10,2) NOT NULL, category VARCHAR(20) NOT NULL, containsAlcohol BIT NOT NULL DEFAULT 0);
                    CREATE TABLE UnitItem (productId INTEGER PRIMARY KEY REFERENCES Product(id), stockQuantity INT NOT NULL, minimumThreshold INT NOT NULL DEFAULT 0);
                    INSERT INTO Staff (name, role) VALUES ('Maja', 'Owner');
                    INSERT INTO Product (name, price, category) VALUES ('Chips', 30, 'Snack');
                    INSERT INTO UnitItem (productId, stockQuantity) VALUES (1, 10);
                    """;
                command.ExecuteNonQuery();
            }

            var database = new SqlDatabaseHandler($"Data Source={oldPath}");
            DatabaseInitializer.Initialize(database);

            Assert.Equal("Maja", database.GetStaffByPhone("+4511111111")?.Name);
            Assert.True(database.GetAllProducts().Single().IsActive);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (var file in new[] { oldPath, oldPath + "-wal", oldPath + "-shm" })
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
        }
    }
}
