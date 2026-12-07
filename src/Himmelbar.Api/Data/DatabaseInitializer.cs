using Himmelbar.Logic.Models;
using Himmelbar.Logic.Services;
using Himmelbar.Shared.Enums;
using Microsoft.Data.Sqlite;

namespace Himmelbar.Api.Data;

/// <summary>
/// Creates the database tables on startup, upgrades databases created by earlier versions, and fills an
/// empty database with a starting menu, tables, ingredients and staff. After that the owner maintains
/// the menu in the staff app ("Menukort og priser").
/// </summary>
public static class DatabaseInitializer
{
    /// <summary>
    /// The seeded staff with their login numbers. The numbers are needed to log in to the staff app
    /// (mobile number + temporary code).
    /// </summary>
    public static readonly IReadOnlyList<(string Name, string PhoneNumber, StaffRole Role)> SeedStaffMembers =
    [
        ("Maja", "+4511111111", StaffRole.Owner),
        ("Jonas", "+4522222222", StaffRole.Bartender),
        ("Sara", "+4533333333", StaffRole.Bartender),
        ("Ali", "+4544444444", StaffRole.Kitchen)
    ];

    public static void Initialize(SqlDatabaseHandler database)
    {
        using (var connection = database.OpenConnection())
        {
            // WAL (write-ahead logging) lets guests read the menu while an order is being written,
            // which gives better response times with many concurrent users.
            Execute(connection, null, "PRAGMA journal_mode = WAL;");
            Execute(connection, null, DatabaseSchema.CreateTables);
            Migrate(connection);

            using var countProducts = SqlDatabaseHandler.CreateCommand(connection, null, "SELECT COUNT(*) FROM Product;");
            if (Convert.ToInt32(countProducts.ExecuteScalar()) > 0)
            {
                return; // The database already has data - never overwrite it.
            }
        }

        Seed(database);
    }

    /// <summary>
    /// Brings a database created by the MVP version up to date. Each step is safe to run again.
    /// </summary>
    private static void Migrate(SqliteConnection connection)
    {
        // "Menukort og priser": products can be hidden instead of deleted.
        AddColumnIfMissing(connection, "Product", "isActive", "BIT NOT NULL DEFAULT 1");

        // "Brugere og roller": staff log in with their mobile number.
        AddColumnIfMissing(connection, "Staff", "phoneNumber", "VARCHAR(20) NULL");
        Execute(connection, null, "CREATE UNIQUE INDEX IF NOT EXISTS UX_Staff_phoneNumber ON Staff(phoneNumber);");

        // Staff seeded by the MVP version had no phone number and therefore could not log in.
        foreach (var (name, phoneNumber, _) in SeedStaffMembers)
        {
            Execute(connection, null,
                """
                UPDATE Staff SET phoneNumber = $phoneNumber
                WHERE name = $name AND phoneNumber IS NULL
                  AND NOT EXISTS (SELECT 1 FROM Staff WHERE phoneNumber = $phoneNumber);
                """,
                ("$name", name), ("$phoneNumber", phoneNumber));
        }
    }

    private static void AddColumnIfMissing(SqliteConnection connection, string table, string column, string definition)
    {
        // PRAGMA table_info lists the table's columns; table/column names are constants from this class.
        using var command = SqlDatabaseHandler.CreateCommand(connection, null, $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = $column;",
            ("$column", column));
        if (Convert.ToInt32(command.ExecuteScalar()) == 0)
        {
            Execute(connection, null, $"ALTER TABLE \"{table}\" ADD COLUMN {column} {definition};");
        }
    }

    private static void Seed(SqlDatabaseHandler database)
    {
        Dictionary<string, Ingredient> ingredients;

        // Tables, staff and ingredients are inserted directly in one transaction.
        using (var connection = database.OpenConnection())
        using (var transaction = connection.BeginTransaction(deferred: false))
        {
            SeedStaff(connection, transaction);
            SeedTables(connection, transaction);
            ingredients = SeedIngredients(connection, transaction);
            transaction.Commit();
        }

        // Products and recipes are created exactly as the class diagram describes:
        // through ProductFactory and saved through IProductRepository.SaveProduct/SaveRecipe.
        SeedProducts(database, ingredients);
    }

    private static void SeedStaff(SqliteConnection connection, SqliteTransaction transaction)
    {
        foreach (var (name, phoneNumber, role) in SeedStaffMembers)
        {
            Execute(connection, transaction,
                "INSERT INTO Staff (name, phoneNumber, role) VALUES ($name, $phoneNumber, $role);",
                ("$name", name), ("$phoneNumber", phoneNumber), ("$role", role.ToString()));
        }
    }

    /// <summary>
    /// 10 indoor tables (101-110) and 15 tables on the rooftop terrace (201-215) with 4 seats each,
    /// i.e. room for 100 guests as described in the case. The QR code value is the one used in the
    /// URL /menu?table=..., e.g. "terrace-04" as in the report.
    /// </summary>
    private static void SeedTables(SqliteConnection connection, SqliteTransaction transaction)
    {
        for (var i = 1; i <= 10; i++)
        {
            InsertTable(connection, transaction, 100 + i, TableArea.Indoor, $"indoor-{i:00}");
        }

        for (var i = 1; i <= 15; i++)
        {
            InsertTable(connection, transaction, 200 + i, TableArea.Rooftop, $"terrace-{i:00}");
        }
    }

    private static void InsertTable(SqliteConnection connection, SqliteTransaction transaction, int tableNumber, TableArea area, string qrCode)
    {
        Execute(connection, transaction,
            "INSERT INTO \"Table\" (tableNumber, area, seatCount, isOpen, qrCode) VALUES ($tableNumber, $area, 4, 1, $qrCode);",
            ("$tableNumber", tableNumber), ("$area", area.ToString()), ("$qrCode", qrCode));
    }

    /// <summary>
    /// Ingredients and their stock. The unit must match the unit in the recipe lines.
    /// Bourbon is deliberately low (enough for 3 Old Fashioned), so "Udsolgt" can be demonstrated.
    /// </summary>
    private static Dictionary<string, Ingredient> SeedIngredients(SqliteConnection connection, SqliteTransaction transaction)
    {
        (string Name, decimal Stock, string Unit, decimal Minimum)[] seed =
        [
            ("Hvid rom", 300, "cl", 70),
            ("Vodka", 350, "cl", 70),
            ("Gin", 300, "cl", 70),
            ("Bourbon", 18, "cl", 70),
            ("Kaffelikør", 150, "cl", 35),
            ("Aperol", 300, "cl", 70),
            ("Prosecco", 750, "cl", 150),
            ("Espresso", 120, "cl", 30),
            ("Limesaft", 250, "cl", 50),
            ("Sukkerlage", 200, "cl", 40),
            ("Frisk mynte", 400, "blade", 80),
            ("Danskvand", 1500, "cl", 300),
            ("Tonic", 1200, "cl", 300),
            ("Ingefærøl", 1200, "cl", 300),
            ("Tranebærjuice", 600, "cl", 100),
            ("Angostura bitter", 200, "stænk", 30),
            ("Agurk", 120, "skiver", 20)
        ];

        var ingredients = new Dictionary<string, Ingredient>();
        foreach (var (name, stock, unit, minimum) in seed)
        {
            using var command = SqlDatabaseHandler.CreateCommand(connection, transaction,
                "INSERT INTO Ingredient (name, stockQuantity, unit, minimumThreshold) VALUES ($name, $stock, $unit, $minimum) RETURNING id;",
                ("$name", name), ("$stock", stock), ("$unit", unit), ("$minimum", minimum));

            ingredients[name] = new Ingredient
            {
                Id = Convert.ToInt32(command.ExecuteScalar()),
                Name = name,
                StockQuantity = stock,
                Unit = unit,
                MinimumThreshold = minimum
            };
        }

        return ingredients;
    }

    private static void SeedProducts(SqlDatabaseHandler database, Dictionary<string, Ingredient> ingredients)
    {
        var factory = new ProductFactory();

        // Local helper: creates a cocktail/mocktail with its recipe.
        void AddCocktail(ProductCategory category, string name, string description, decimal price, bool containsAlcohol,
            string glassType, int preparationTimeMinutes, string instructions, params (string Ingredient, decimal Amount)[] lines)
        {
            var cocktail = (Cocktail)factory.CreateProduct(category, name, description, price, containsAlcohol);
            cocktail.GlassType = glassType;
            cocktail.PreparationTimeMinutes = preparationTimeMinutes;
            database.SaveProduct(cocktail);

            var recipe = new Recipe { CocktailId = cocktail.Id, Instructions = instructions };
            foreach (var (ingredientName, amount) in lines)
            {
                var ingredient = ingredients[ingredientName];
                recipe.RecipeLines.Add(new RecipeLine { Ingredient = ingredient, Amount = amount, Unit = ingredient.Unit });
            }

            if (!database.SaveRecipe(recipe))
            {
                throw new InvalidOperationException($"Opskriften til {name} kunne ikke gemmes.");
            }
        }

        // Local helper: creates a unit item (beer, wine, snack).
        void AddUnitItem(ProductCategory category, string name, string description, decimal price, bool containsAlcohol,
            int stockQuantity, int minimumThreshold)
        {
            var unitItem = (UnitItem)factory.CreateProduct(category, name, description, price, containsAlcohol);
            unitItem.StockQuantity = stockQuantity;
            unitItem.MinimumThreshold = minimumThreshold;
            database.SaveProduct(unitItem);
        }

        // --- Cocktails ---
        AddCocktail(ProductCategory.Cocktail, "Mojito", "Frisk klassiker med hvid rom, lime og mynte.", 95m, true,
            "Highball", 4, "Mudl mynte med sukkerlage og limesaft. Tilsæt rom og is, top med danskvand.",
            ("Hvid rom", 5), ("Limesaft", 3), ("Sukkerlage", 2), ("Frisk mynte", 8), ("Danskvand", 6));

        AddCocktail(ProductCategory.Cocktail, "Espresso Martini", "Vodka, kaffelikør og frisk espresso.", 110m, true,
            "Martiniglas", 4, "Ryst alle ingredienser hårdt med is og si op i et kølet glas.",
            ("Vodka", 4), ("Kaffelikør", 2), ("Espresso", 3), ("Sukkerlage", 1));

        AddCocktail(ProductCategory.Cocktail, "Aperol Spritz", "Let og bitter-sød med prosecco.", 95m, true,
            "Vinglas", 2, "Fyld glasset med is. Tilsæt prosecco, Aperol og et skvæt danskvand.",
            ("Aperol", 6), ("Prosecco", 9), ("Danskvand", 3));

        AddCocktail(ProductCategory.Cocktail, "Gin & Tonic", "Gin med tonic og agurk.", 89m, true,
            "Ballonglas", 2, "Fyld glasset med is, tilsæt gin og top med tonic. Pynt med agurk.",
            ("Gin", 4), ("Tonic", 15), ("Agurk", 2));

        AddCocktail(ProductCategory.Cocktail, "Moscow Mule", "Vodka, lime og ingefærøl.", 99m, true,
            "Kobberkrus", 3, "Byg på is: vodka, limesaft og top med ingefærøl.",
            ("Vodka", 5), ("Limesaft", 2), ("Ingefærøl", 12));

        AddCocktail(ProductCategory.Cocktail, "Old Fashioned", "Bourbon, sukker og angostura.", 115m, true,
            "Tumbler", 3, "Rør bourbon, sukkerlage og angostura med is. Server på en stor isterning.",
            ("Bourbon", 6), ("Sukkerlage", 1), ("Angostura bitter", 3));

        // --- Mocktails ---
        AddCocktail(ProductCategory.Mocktail, "Virgin Mojito", "Mojito uden alkohol.", 65m, false,
            "Highball", 3, "Mudl mynte med sukkerlage og limesaft. Tilsæt is og top med danskvand.",
            ("Limesaft", 3), ("Sukkerlage", 2), ("Frisk mynte", 8), ("Danskvand", 12));

        AddCocktail(ProductCategory.Mocktail, "Cranberry Fizz", "Tranebær, lime og danskvand.", 60m, false,
            "Highball", 2, "Byg på is: tranebærjuice, limesaft og top med danskvand.",
            ("Tranebærjuice", 10), ("Limesaft", 2), ("Danskvand", 8));

        AddCocktail(ProductCategory.Mocktail, "Ginger Cooler", "Ingefærøl, lime og agurk.", 60m, false,
            "Tumbler", 2, "Byg på is: ingefærøl og limesaft. Pynt med agurk.",
            ("Ingefærøl", 15), ("Limesaft", 2), ("Agurk", 2));

        // --- Beer ---
        AddUnitItem(ProductCategory.Beer, "Pilsner", "Klassisk dansk pilsner, 33 cl.", 45m, true, 120, 24);
        AddUnitItem(ProductCategory.Beer, "IPA", "Humlet India Pale Ale, 33 cl.", 55m, true, 60, 12);
        AddUnitItem(ProductCategory.Beer, "Alkoholfri øl", "Alkoholfri pilsner, 33 cl.", 40m, false, 48, 12);

        // --- Wine ---
        AddUnitItem(ProductCategory.Wine, "Husets hvidvin", "Glas, 15 cl.", 75m, true, 40, 10);
        AddUnitItem(ProductCategory.Wine, "Husets rødvin", "Glas, 15 cl.", 75m, true, 40, 10);
        AddUnitItem(ProductCategory.Wine, "Rosé", "Glas, 15 cl.", 75m, true, 30, 8);

        // --- Snacks/food ---
        AddUnitItem(ProductCategory.Snack, "Saltede mandler", "Ristede mandler med havsalt.", 35m, false, 40, 10);
        AddUnitItem(ProductCategory.Snack, "Oliven", "Marinerede grønne oliven.", 40m, false, 30, 8);
        AddUnitItem(ProductCategory.Snack, "Chips", "Sprøde kartoffelchips.", 30m, false, 50, 10);
        AddUnitItem(ProductCategory.Snack, "Nachos med dip", "Nachos med salsa og cremefraiche.", 65m, false, 25, 6);
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction? transaction, string sql,
        params (string Name, object? Value)[] parameters)
    {
        using var command = SqlDatabaseHandler.CreateCommand(connection, transaction, sql, parameters);
        command.ExecuteNonQuery();
    }
}
