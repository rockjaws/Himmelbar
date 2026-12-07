using Himmelbar.Logic.Interfaces;
using Himmelbar.Logic.Models;
using Himmelbar.Logic.Services;
using Himmelbar.Shared.Enums;
using Microsoft.Data.Sqlite;

namespace Himmelbar.Api.Data;

/// <summary>
/// All communication with the SQLite database (SqlDatabaseHandler in the class diagram).
/// Realizes the four repository interfaces, so the domain classes in Himmelbar.Logic never contain
/// SQL or know about the database (Repository pattern).
///
/// The class diagram shows the field "dbConnection: SqlConnection". Here a new connection is opened
/// per call from <see cref="_connectionString"/> instead (connections are reused by connection pooling).
/// A shared connection is not thread-safe, and the system must handle up to 100 concurrent users
/// (FURPS+: Performance).
/// </summary>
public class SqlDatabaseHandler : IUserRepository, IOrderRepository, IStockRepository, IProductRepository
{
    // Error code SQLite uses when a UNIQUE, CHECK or FOREIGN KEY constraint is violated.
    private const int SqliteConstraintError = 19;

    // The order number is the order's id + 99, so the first order gets number 100 (as in the wireframe "ordre #100").
    private const int OrderNumberOffset = 99;

    private readonly string _connectionString;

    // SqlDatabaseHandler "uses" ProductFactory in the class diagram: rows from the Product table
    // are turned into the right subclass (Cocktail or UnitItem) through the factory.
    private readonly ProductFactory _productFactory = new();

    public SqlDatabaseHandler(string connectionString)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString)
        {
            // SQLite only enforces foreign keys when it is switched on for each connection.
            ForeignKeys = true,
            // Seconds a command waits for the write lock if another order is being processed.
            DefaultTimeout = 30,
            Pooling = true
        };
        _connectionString = builder.ToString();
    }

    /// <summary>Opens a new connection. Also used by DatabaseInitializer.</summary>
    internal SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    // =========================================================================================
    // IUserRepository
    // =========================================================================================

    public bool SaveGuest(Guest guest)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            "INSERT INTO Guest (name, phoneNumber) VALUES ($name, $phoneNumber) RETURNING id;",
            ("$name", guest.Name),
            ("$phoneNumber", guest.PhoneNumber));

        try
        {
            guest.Id = Convert.ToInt32(command.ExecuteScalar());
            return true;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == SqliteConstraintError)
        {
            // UQ phoneNumber: someone else registered the same number just now.
            return false;
        }
    }

    public Guest? GetGuestByPhone(string phoneNumber)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            "SELECT id, name, phoneNumber FROM Guest WHERE phoneNumber = $phoneNumber;",
            ("$phoneNumber", phoneNumber));
        using var reader = command.ExecuteReader();

        if (!reader.Read())
        {
            return null;
        }

        var guest = new Guest(this, this)
        {
            Id = reader.Int("id"),
            Name = reader.String("name"),
            PhoneNumber = reader.String("phoneNumber")
        };

        // A profile can only be created after answering "yes" to 18+ (sequence diagram 1),
        // so every guest in the database has confirmed their age.
        guest.VerifyAge(true);
        return guest;
    }

    public bool DeleteGuestData(int guestId)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);

        // The guest's orders are personal data and are deleted together with the profile (GDPR).
        // Order lines are deleted automatically through ON DELETE CASCADE.
        using (var deleteOrders = CreateCommand(connection, transaction,
                   "DELETE FROM \"Order\" WHERE guestId = $guestId;", ("$guestId", guestId)))
        {
            deleteOrders.ExecuteNonQuery();
        }

        int deletedGuests;
        using (var deleteGuest = CreateCommand(connection, transaction,
                   "DELETE FROM Guest WHERE id = $guestId;", ("$guestId", guestId)))
        {
            deletedGuests = deleteGuest.ExecuteNonQuery();
        }

        transaction.Commit();
        return deletedGuests > 0;
    }

    public Staff? GetStaffById(int staffId) =>
        LoadStaff("WHERE id = $id", ("$id", staffId)).FirstOrDefault();

    public Staff? GetStaffByPhone(string phoneNumber) =>
        LoadStaff("WHERE phoneNumber = $phoneNumber", ("$phoneNumber", phoneNumber)).FirstOrDefault();

    public List<Staff> GetAllStaff() => LoadStaff("ORDER BY name, id");

    public bool SaveStaff(Staff staff)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            "INSERT INTO Staff (name, phoneNumber, role) VALUES ($name, $phoneNumber, $role) RETURNING id;",
            ("$name", staff.Name),
            ("$phoneNumber", staff.PhoneNumber),
            ("$role", staff.Role.ToString()));

        try
        {
            staff.Id = Convert.ToInt32(command.ExecuteScalar());
            return true;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == SqliteConstraintError)
        {
            // UX_Staff_phoneNumber: another staff member already uses this number.
            return false;
        }
    }

    public bool UpdateStaffRole(int staffId, StaffRole role)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            "UPDATE Staff SET role = $role WHERE id = $id;",
            ("$role", role.ToString()), ("$id", staffId));
        return command.ExecuteNonQuery() > 0;
    }

    public bool DeleteStaff(int staffId)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);

        // The orders stay (they belong to the guests), but no longer point to the deleted staff member.
        using (var unlinkOrders = CreateCommand(connection, transaction,
                   "UPDATE \"Order\" SET staffId = NULL WHERE staffId = $id;", ("$id", staffId)))
        {
            unlinkOrders.ExecuteNonQuery();
        }

        int deleted;
        using (var deleteStaff = CreateCommand(connection, transaction,
                   "DELETE FROM Staff WHERE id = $id;", ("$id", staffId)))
        {
            deleted = deleteStaff.ExecuteNonQuery();
        }

        transaction.Commit();
        return deleted > 0;
    }

    /// <summary>Loads staff members. <paramref name="whereAndOrderSql"/> is a fixed SQL fragment from this class.</summary>
    private List<Staff> LoadStaff(string whereAndOrderSql, params (string Name, object? Value)[] parameters)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            $"SELECT id, name, phoneNumber, role FROM Staff {whereAndOrderSql};", parameters);
        using var reader = command.ExecuteReader();

        var staff = new List<Staff>();
        while (reader.Read())
        {
            staff.Add(new Staff
            {
                Id = reader.Int("id"),
                Name = reader.String("name"),
                PhoneNumber = reader.NullableString("phoneNumber") ?? string.Empty,
                Role = Enum.Parse<StaffRole>(reader.String("role"))
            });
        }

        return staff;
    }

    // =========================================================================================
    // IOrderRepository
    // =========================================================================================

    public bool SaveOrder(Order order)
    {
        if (order.Table is null)
        {
            throw new InvalidOperationException("Ordren skal have et bord, før den kan gemmes.");
        }

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);

        // 1) Insert the order with a temporary unique order number to get an id assigned.
        int orderId;
        using (var insertOrder = CreateCommand(connection, transaction,
                   """
                   INSERT INTO "Order" (orderNumber, createdAt, status, isIdCheckRequired, guestId, tableId, staffId)
                   VALUES ($tempNumber, $createdAt, $status, $isIdCheckRequired, $guestId, $tableId, $staffId)
                   RETURNING id;
                   """,
                   ("$tempNumber", Guid.NewGuid().ToString("N")),
                   ("$createdAt", order.CreatedAt),
                   ("$status", order.Status.ToString()),
                   ("$isIdCheckRequired", order.IsIdCheckRequired),
                   ("$guestId", order.GuestId),
                   ("$tableId", order.Table.Id),
                   ("$staffId", order.StaffId)))
        {
            orderId = Convert.ToInt32(insertOrder.ExecuteScalar());
        }

        // 2) The real order number is derived from the id. Ids are never reused (AUTOINCREMENT),
        //    so order numbers stay unique - also after an order has been deleted.
        var orderNumber = (orderId + OrderNumberOffset).ToString();
        using (var setNumber = CreateCommand(connection, transaction,
                   "UPDATE \"Order\" SET orderNumber = $orderNumber WHERE id = $id;",
                   ("$orderNumber", orderNumber),
                   ("$id", orderId)))
        {
            setNumber.ExecuteNonQuery();
        }

        // 3) The order lines (composition: they are always saved together with the order).
        var lineIds = new List<int>();
        foreach (var line in order.OrderLines)
        {
            using var insertLine = CreateCommand(connection, transaction,
                """
                INSERT INTO OrderLine (quantity, customization, barNote, orderId, productId)
                VALUES ($quantity, $customization, $barNote, $orderId, $productId)
                RETURNING id;
                """,
                ("$quantity", line.Quantity),
                ("$customization", line.Customization),
                ("$barNote", line.BarNote),
                ("$orderId", orderId),
                ("$productId", line.Product.Id));
            lineIds.Add(Convert.ToInt32(insertLine.ExecuteScalar()));
        }

        transaction.Commit();

        // Only update the object in memory once everything has been saved.
        order.Id = orderId;
        order.OrderNumber = orderNumber;
        for (var i = 0; i < lineIds.Count; i++)
        {
            order.OrderLines[i].Id = lineIds[i];
        }

        return true;
    }

    public List<Order> GetOrdersByGuest(int guestId) =>
        LoadOrders("WHERE o.guestId = $guestId", "ORDER BY o.createdAt DESC, o.id DESC", ("$guestId", guestId));

    public bool UpdateOrderStatus(int orderId, OrderStatus newStatus, int? staffId = null)
    {
        // Status may only move forward, so the row is only updated if its current status in the
        // database comes before the new one. This stops two staff members pressing at the same time
        // from moving an order backwards (e.g. from Ready back to Preparing).
        var earlierStatuses = Enum.GetValues<OrderStatus>().Where(status => status < newStatus).ToList();
        if (earlierStatuses.Count == 0)
        {
            return false;
        }

        var parameters = new List<(string, object?)> { ("$id", orderId), ("$newStatus", newStatus.ToString()), ("$staffId", staffId) };
        var placeholders = new List<string>();
        for (var i = 0; i < earlierStatuses.Count; i++)
        {
            placeholders.Add($"$previous{i}");
            parameters.Add(($"$previous{i}", earlierStatuses[i].ToString()));
        }

        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            // COALESCE keeps the current staff member when no new one is given.
            $"UPDATE \"Order\" SET status = $newStatus, staffId = COALESCE($staffId, staffId) WHERE id = $id AND status IN ({string.Join(", ", placeholders)});",
            parameters.ToArray());
        return command.ExecuteNonQuery() > 0;
    }

    public Table? GetTableByQrCode(string qrCode)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            "SELECT id, tableNumber, area, seatCount, isOpen, qrCode FROM \"Table\" WHERE qrCode = $qrCode;",
            ("$qrCode", qrCode));
        using var reader = command.ExecuteReader();
        return reader.Read() ? MapTable(reader, "id") : null;
    }

    public bool DeleteOrder(int orderId)
    {
        using var connection = OpenConnection();
        // Order lines are deleted automatically through ON DELETE CASCADE.
        using var command = CreateCommand(connection, null,
            "DELETE FROM \"Order\" WHERE id = $id;", ("$id", orderId));
        return command.ExecuteNonQuery() > 0;
    }

    public Order? GetOrderById(int orderId) =>
        LoadOrders("WHERE o.id = $id", string.Empty, ("$id", orderId)).FirstOrDefault();

    public List<Order> GetActiveOrders() =>
        LoadOrders("WHERE o.status <> $delivered", "ORDER BY o.createdAt, o.id",
            ("$delivered", OrderStatus.Delivered.ToString()));

    public List<Table> GetAllTables()
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            "SELECT id, tableNumber, area, seatCount, isOpen, qrCode FROM \"Table\" ORDER BY tableNumber;");
        using var reader = command.ExecuteReader();

        var tables = new List<Table>();
        while (reader.Read())
        {
            tables.Add(MapTable(reader, "id"));
        }

        return tables;
    }

    // =========================================================================================
    // IStockRepository
    // =========================================================================================

    public Ingredient? GetIngredientById(int ingredientId)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            "SELECT id, name, stockQuantity, unit, minimumThreshold FROM Ingredient WHERE id = $id;",
            ("$id", ingredientId));
        using var reader = command.ExecuteReader();
        return reader.Read() ? MapIngredient(reader, "id") : null;
    }

    /// <summary>
    /// Transaction-safe stock deduction (FURPS+: Reliability).
    ///
    /// The transaction starts with BEGIN IMMEDIATE, which takes the database write lock right away.
    /// While the lock is held no other order can change stock, so stock can safely be read, checked
    /// with the domain rules (OrderLine.DeductFromStock → Product.ReduceStock) and written back.
    /// If two tables order the last unit at the same time, one waits for the other and then gets
    /// "false" because stock is now empty. CHECK (stockQuantity >= 0) in the database is an extra
    /// safeguard against negative stock.
    /// </summary>
    public bool UpdateStockTransaction(IReadOnlyList<OrderLine> orderLines)
    {
        if (orderLines.Count == 0)
        {
            return true;
        }

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);

        // A fresh copy of products and ingredients, read INSIDE the transaction. Ingredients are
        // shared objects, so two drinks using the same ingredient deduct from the same stock.
        var products = LoadProducts(connection, transaction);
        var touchedProducts = new HashSet<Product>();

        foreach (var line in orderLines)
        {
            if (!products.TryGetValue(line.Product.Id, out var currentProduct))
            {
                transaction.Rollback();
                return false;
            }

            // The domain rule decides whether there is enough stock. It only changes objects in memory.
            var currentLine = new OrderLine { Product = currentProduct, Quantity = line.Quantity };
            if (!currentLine.DeductFromStock())
            {
                // Insufficient stock: nothing has been written to the database yet, and the rollback
                // releases the lock (sequence diagram 2: "insufficient stock (rollback)").
                transaction.Rollback();
                return false;
            }

            touchedProducts.Add(currentProduct);
        }

        // Every line could be deducted: write the new stock levels back.
        var touchedIngredients = touchedProducts
            .OfType<Cocktail>()
            .Where(cocktail => cocktail.Recipe is not null)
            .SelectMany(cocktail => cocktail.Recipe!.RecipeLines.Select(line => line.Ingredient))
            .Distinct();

        foreach (var ingredient in touchedIngredients)
        {
            using var update = CreateCommand(connection, transaction,
                "UPDATE Ingredient SET stockQuantity = $stockQuantity WHERE id = $id;",
                ("$stockQuantity", ingredient.StockQuantity),
                ("$id", ingredient.Id));
            update.ExecuteNonQuery();
        }

        foreach (var unitItem in touchedProducts.OfType<UnitItem>())
        {
            using var update = CreateCommand(connection, transaction,
                "UPDATE UnitItem SET stockQuantity = $stockQuantity WHERE productId = $productId;",
                ("$stockQuantity", unitItem.StockQuantity),
                ("$productId", unitItem.Id));
            update.ExecuteNonQuery();
        }

        transaction.Commit();
        return true;
    }

    public bool UpdateUnitItemStock(int productId, int quantity)
    {
        if (quantity < 0)
        {
            return false;
        }

        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            "UPDATE UnitItem SET stockQuantity = $quantity WHERE productId = $productId;",
            ("$quantity", quantity),
            ("$productId", productId));
        return command.ExecuteNonQuery() > 0;
    }

    public bool CheckStockAvailability(int productId, int quantity)
    {
        if (quantity < 1)
        {
            return false;
        }

        // The menu is small (few products and ingredients), so it is simplest and fast enough to
        // load all of it and let the domain class (Product.IsAvailable) decide.
        using var connection = OpenConnection();
        var products = LoadProducts(connection, null);
        // Hidden products cannot be ordered, so they are never "available".
        return products.TryGetValue(productId, out var product) && product.IsActive && product.IsAvailable(quantity);
    }

    public List<Ingredient> GetAllIngredients()
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            "SELECT id, name, stockQuantity, unit, minimumThreshold FROM Ingredient ORDER BY name;");
        using var reader = command.ExecuteReader();

        var ingredients = new List<Ingredient>();
        while (reader.Read())
        {
            ingredients.Add(MapIngredient(reader, "id"));
        }

        return ingredients;
    }

    public bool SaveIngredient(Ingredient ingredient)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            """
            INSERT INTO Ingredient (name, stockQuantity, unit, minimumThreshold)
            VALUES ($name, $stockQuantity, $unit, $minimumThreshold)
            RETURNING id;
            """,
            ("$name", ingredient.Name),
            ("$stockQuantity", ingredient.StockQuantity),
            ("$unit", ingredient.Unit),
            ("$minimumThreshold", ingredient.MinimumThreshold));

        try
        {
            ingredient.Id = Convert.ToInt32(command.ExecuteScalar());
            return true;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == SqliteConstraintError)
        {
            // UQ name: the ingredient already exists (or the values break a CHECK constraint).
            return false;
        }
    }

    public bool AdjustIngredientStock(int ingredientId, decimal amount)
    {
        // One UPDATE that both changes and checks the stock is atomic in SQLite, so a delivery or waste
        // registration can never overwrite a deduction from an order placed at the same moment.
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            "UPDATE Ingredient SET stockQuantity = stockQuantity + $amount WHERE id = $id AND stockQuantity + $amount >= 0;",
            ("$amount", amount), ("$id", ingredientId));
        return command.ExecuteNonQuery() > 0;
    }

    public bool UpdateIngredientStock(int ingredientId, decimal quantity)
    {
        if (quantity < 0)
        {
            return false;
        }

        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            "UPDATE Ingredient SET stockQuantity = $quantity WHERE id = $id;",
            ("$quantity", quantity), ("$id", ingredientId));
        return command.ExecuteNonQuery() > 0;
    }

    public bool AdjustUnitItemStock(int productId, int amount)
    {
        // Atomic for the same reason as AdjustIngredientStock.
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            "UPDATE UnitItem SET stockQuantity = stockQuantity + $amount WHERE productId = $productId AND stockQuantity + $amount >= 0;",
            ("$amount", amount), ("$productId", productId));
        return command.ExecuteNonQuery() > 0;
    }

    // =========================================================================================
    // IProductRepository
    // =========================================================================================

    public List<Product> GetAllProducts()
    {
        using var connection = OpenConnection();
        return LoadProducts(connection, null).Values
            .OrderBy(product => product.Category)
            .ThenBy(product => product.Name)
            .ToList();
    }

    public bool SaveProduct(Product product)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);

        int productId;
        using (var insertProduct = CreateCommand(connection, transaction,
                   """
                   INSERT INTO Product (name, description, price, category, containsAlcohol, isActive)
                   VALUES ($name, $description, $price, $category, $containsAlcohol, $isActive)
                   RETURNING id;
                   """,
                   ("$name", product.Name),
                   ("$description", product.Description),
                   ("$price", product.Price),
                   ("$category", product.Category.ToString()),
                   ("$containsAlcohol", product.ContainsAlcohol),
                   ("$isActive", product.IsActive)))
        {
            productId = Convert.ToInt32(insertProduct.ExecuteScalar());
        }

        // The inheritance from the class diagram is stored as subtype tables, where productId is both
        // the primary key and a foreign key to Product (ER diagram: "is a").
        using (var insertSubtype = product switch
               {
                   Cocktail cocktail => CreateCommand(connection, transaction,
                       "INSERT INTO Cocktail (productId, glassType, preparationTimeMinutes) VALUES ($productId, $glassType, $preparationTimeMinutes);",
                       ("$productId", productId),
                       ("$glassType", cocktail.GlassType),
                       ("$preparationTimeMinutes", cocktail.PreparationTimeMinutes)),
                   UnitItem unitItem => CreateCommand(connection, transaction,
                       "INSERT INTO UnitItem (productId, stockQuantity, minimumThreshold) VALUES ($productId, $stockQuantity, $minimumThreshold);",
                       ("$productId", productId),
                       ("$stockQuantity", unitItem.StockQuantity),
                       ("$minimumThreshold", unitItem.MinimumThreshold)),
                   _ => throw new ArgumentException($"Ukendt produkttype: {product.GetType().Name}", nameof(product))
               })
        {
            insertSubtype.ExecuteNonQuery();
        }

        transaction.Commit();
        product.Id = productId;
        return true;
    }

    public Recipe? GetRecipeByCocktailId(int cocktailId)
    {
        using var connection = OpenConnection();

        Recipe recipe;
        using (var recipeCommand = CreateCommand(connection, null,
                   "SELECT id, instructions, cocktailId FROM Recipe WHERE cocktailId = $cocktailId;",
                   ("$cocktailId", cocktailId)))
        using (var reader = recipeCommand.ExecuteReader())
        {
            if (!reader.Read())
            {
                return null;
            }

            recipe = new Recipe
            {
                Id = reader.Int("id"),
                Instructions = reader.String("instructions"),
                CocktailId = reader.Int("cocktailId")
            };
        }

        using var linesCommand = CreateCommand(connection, null,
            """
            SELECT rl.id, rl.amount, rl.unit,
                   i.id AS ingredientId, i.name, i.stockQuantity, i.unit AS ingredientUnit, i.minimumThreshold
            FROM RecipeLine rl
            JOIN Ingredient i ON i.id = rl.ingredientId
            WHERE rl.recipeId = $recipeId
            ORDER BY rl.id;
            """,
            ("$recipeId", recipe.Id));
        using var linesReader = linesCommand.ExecuteReader();

        while (linesReader.Read())
        {
            recipe.RecipeLines.Add(new RecipeLine
            {
                Id = linesReader.Int("id"),
                Amount = linesReader.Decimal("amount"),
                Unit = linesReader.String("unit"),
                Ingredient = new Ingredient
                {
                    Id = linesReader.Int("ingredientId"),
                    Name = linesReader.String("name"),
                    StockQuantity = linesReader.Decimal("stockQuantity"),
                    Unit = linesReader.String("ingredientUnit"),
                    MinimumThreshold = linesReader.Decimal("minimumThreshold")
                }
            });
        }

        return recipe;
    }

    public bool SaveRecipe(Recipe recipe)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);

        try
        {
            int recipeId;
            using (var insertRecipe = CreateCommand(connection, transaction,
                       "INSERT INTO Recipe (instructions, cocktailId) VALUES ($instructions, $cocktailId) RETURNING id;",
                       ("$instructions", recipe.Instructions),
                       ("$cocktailId", recipe.CocktailId)))
            {
                recipeId = Convert.ToInt32(insertRecipe.ExecuteScalar());
            }

            var lineIds = new List<int>();
            foreach (var line in recipe.RecipeLines)
            {
                using var insertLine = CreateCommand(connection, transaction,
                    """
                    INSERT INTO RecipeLine (amount, unit, recipeId, ingredientId)
                    VALUES ($amount, $unit, $recipeId, $ingredientId)
                    RETURNING id;
                    """,
                    ("$amount", line.Amount),
                    ("$unit", line.Unit),
                    ("$recipeId", recipeId),
                    ("$ingredientId", line.Ingredient.Id));
                lineIds.Add(Convert.ToInt32(insertLine.ExecuteScalar()));
            }

            transaction.Commit();

            recipe.Id = recipeId;
            for (var i = 0; i < lineIds.Count; i++)
            {
                recipe.RecipeLines[i].Id = lineIds[i];
            }

            return true;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == SqliteConstraintError)
        {
            // The cocktail already has a recipe (UQ cocktailId), or the cocktail/ingredient does not exist.
            return false;
        }
    }

    public bool UpdateProduct(Product product)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);

        using (var updateProduct = CreateCommand(connection, transaction,
                   """
                   UPDATE Product
                   SET name = $name, description = $description, price = $price, category = $category,
                       containsAlcohol = $containsAlcohol, isActive = $isActive
                   WHERE id = $id;
                   """,
                   ("$name", product.Name),
                   ("$description", product.Description),
                   ("$price", product.Price),
                   ("$category", product.Category.ToString()),
                   ("$containsAlcohol", product.ContainsAlcohol),
                   ("$isActive", product.IsActive),
                   ("$id", product.Id)))
        {
            if (updateProduct.ExecuteNonQuery() == 0)
            {
                return false; // Unknown product - the transaction is rolled back when disposed.
            }
        }

        // The subtype row must already exist: a cocktail cannot become a unit item or the other way round.
        // Stock (UnitItem.stockQuantity) is deliberately not touched - it is changed on the stock page.
        using (var updateSubtype = product switch
               {
                   Cocktail cocktail => CreateCommand(connection, transaction,
                       "UPDATE Cocktail SET glassType = $glassType, preparationTimeMinutes = $preparationTimeMinutes WHERE productId = $id;",
                       ("$glassType", cocktail.GlassType),
                       ("$preparationTimeMinutes", cocktail.PreparationTimeMinutes),
                       ("$id", product.Id)),
                   UnitItem unitItem => CreateCommand(connection, transaction,
                       "UPDATE UnitItem SET minimumThreshold = $minimumThreshold WHERE productId = $id;",
                       ("$minimumThreshold", unitItem.MinimumThreshold),
                       ("$id", product.Id)),
                   _ => throw new ArgumentException($"Ukendt produkttype: {product.GetType().Name}", nameof(product))
               })
        {
            if (updateSubtype.ExecuteNonQuery() == 0)
            {
                return false;
            }
        }

        transaction.Commit();
        return true;
    }

    public bool UpdateRecipe(Recipe recipe)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);

        try
        {
            // Find the cocktail's existing recipe, so its id stays the same.
            int? recipeId;
            using (var findRecipe = CreateCommand(connection, transaction,
                       "SELECT id FROM Recipe WHERE cocktailId = $cocktailId;", ("$cocktailId", recipe.CocktailId)))
            {
                var result = findRecipe.ExecuteScalar();
                recipeId = result is null ? null : Convert.ToInt32(result);
            }

            if (recipeId is null)
            {
                using var insertRecipe = CreateCommand(connection, transaction,
                    "INSERT INTO Recipe (instructions, cocktailId) VALUES ($instructions, $cocktailId) RETURNING id;",
                    ("$instructions", recipe.Instructions), ("$cocktailId", recipe.CocktailId));
                recipeId = Convert.ToInt32(insertRecipe.ExecuteScalar());
            }
            else
            {
                using var updateRecipe = CreateCommand(connection, transaction,
                    "UPDATE Recipe SET instructions = $instructions WHERE id = $id;",
                    ("$instructions", recipe.Instructions), ("$id", recipeId));
                updateRecipe.ExecuteNonQuery();

                // The lines are replaced as a whole (composition: they only exist as part of the recipe).
                using var deleteLines = CreateCommand(connection, transaction,
                    "DELETE FROM RecipeLine WHERE recipeId = $id;", ("$id", recipeId));
                deleteLines.ExecuteNonQuery();
            }

            var lineIds = new List<int>();
            foreach (var line in recipe.RecipeLines)
            {
                using var insertLine = CreateCommand(connection, transaction,
                    """
                    INSERT INTO RecipeLine (amount, unit, recipeId, ingredientId)
                    VALUES ($amount, $unit, $recipeId, $ingredientId)
                    RETURNING id;
                    """,
                    ("$amount", line.Amount),
                    ("$unit", line.Unit),
                    ("$recipeId", recipeId),
                    ("$ingredientId", line.Ingredient.Id));
                lineIds.Add(Convert.ToInt32(insertLine.ExecuteScalar()));
            }

            transaction.Commit();

            recipe.Id = recipeId.Value;
            for (var i = 0; i < lineIds.Count; i++)
            {
                recipe.RecipeLines[i].Id = lineIds[i];
            }

            return true;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == SqliteConstraintError)
        {
            // The cocktail or one of the ingredients does not exist, or an amount is not positive.
            return false;
        }
    }

    // =========================================================================================
    // Loading helpers
    // =========================================================================================

    /// <summary>
    /// Loads the whole menu: products (as Cocktail/UnitItem through ProductFactory), recipes,
    /// recipe lines and ingredients. Each ingredient exists as a single object shared by all
    /// recipes. Can run inside a transaction.
    /// </summary>
    private Dictionary<int, Product> LoadProducts(SqliteConnection connection, SqliteTransaction? transaction)
    {
        var ingredients = new Dictionary<int, Ingredient>();
        using (var command = CreateCommand(connection, transaction,
                   "SELECT id, name, stockQuantity, unit, minimumThreshold FROM Ingredient;"))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                var ingredient = MapIngredient(reader, "id");
                ingredients[ingredient.Id] = ingredient;
            }
        }

        var products = new Dictionary<int, Product>();
        using (var command = CreateCommand(connection, transaction,
                   """
                   SELECT p.id, p.name, p.description, p.price, p.category, p.containsAlcohol, p.isActive,
                          c.glassType, c.preparationTimeMinutes,
                          u.stockQuantity, u.minimumThreshold
                   FROM Product p
                   LEFT JOIN Cocktail c ON c.productId = p.id
                   LEFT JOIN UnitItem u ON u.productId = p.id;
                   """))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                var product = _productFactory.CreateProduct(
                    Enum.Parse<ProductCategory>(reader.String("category")),
                    reader.String("name"),
                    reader.String("description"),
                    reader.Decimal("price"),
                    reader.Bool("containsAlcohol"));
                product.Id = reader.Int("id");
                product.IsActive = reader.Bool("isActive");

                switch (product)
                {
                    case Cocktail cocktail:
                        cocktail.GlassType = reader.NullableString("glassType") ?? string.Empty;
                        cocktail.PreparationTimeMinutes = reader.NullableInt("preparationTimeMinutes") ?? 0;
                        break;
                    case UnitItem unitItem:
                        unitItem.StockQuantity = reader.NullableInt("stockQuantity") ?? 0;
                        unitItem.MinimumThreshold = reader.NullableInt("minimumThreshold") ?? 0;
                        break;
                }

                products[product.Id] = product;
            }
        }

        var recipes = new Dictionary<int, Recipe>();
        using (var command = CreateCommand(connection, transaction,
                   "SELECT id, instructions, cocktailId FROM Recipe;"))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                var recipe = new Recipe
                {
                    Id = reader.Int("id"),
                    Instructions = reader.String("instructions"),
                    CocktailId = reader.Int("cocktailId")
                };
                recipes[recipe.Id] = recipe;

                if (products.TryGetValue(recipe.CocktailId, out var product) && product is Cocktail cocktail)
                {
                    cocktail.Recipe = recipe;
                }
            }
        }

        using (var command = CreateCommand(connection, transaction,
                   "SELECT id, recipeId, ingredientId, amount, unit FROM RecipeLine ORDER BY id;"))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                if (recipes.TryGetValue(reader.Int("recipeId"), out var recipe)
                    && ingredients.TryGetValue(reader.Int("ingredientId"), out var ingredient))
                {
                    recipe.RecipeLines.Add(new RecipeLine
                    {
                        Id = reader.Int("id"),
                        Amount = reader.Decimal("amount"),
                        Unit = reader.String("unit"),
                        Ingredient = ingredient
                    });
                }
            }
        }

        return products;
    }

    /// <summary>
    /// Loads orders with their table and order lines. <paramref name="whereSql"/> and
    /// <paramref name="orderBySql"/> are fixed SQL fragments from this class - values are always
    /// sent as parameters, so SQL injection is not possible.
    /// </summary>
    private List<Order> LoadOrders(string whereSql, string orderBySql, params (string Name, object? Value)[] parameters)
    {
        using var connection = OpenConnection();
        var products = LoadProducts(connection, null);

        var orders = new Dictionary<int, Order>();
        using (var command = CreateCommand(connection, null,
                   $"""
                    SELECT o.id, o.orderNumber, o.createdAt, o.status, o.isIdCheckRequired, o.guestId, o.staffId,
                           t.id AS tableId, t.tableNumber, t.area, t.seatCount, t.isOpen, t.qrCode
                    FROM "Order" o
                    JOIN "Table" t ON t.id = o.tableId
                    {whereSql}
                    {orderBySql};
                    """,
                   parameters))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                var order = new Order(this, this)
                {
                    Id = reader.Int("id"),
                    OrderNumber = reader.String("orderNumber"),
                    CreatedAt = DateTime.SpecifyKind(reader.GetDateTime(reader.GetOrdinal("createdAt")), DateTimeKind.Utc),
                    Status = Enum.Parse<OrderStatus>(reader.String("status")),
                    IsIdCheckRequired = reader.Bool("isIdCheckRequired"),
                    GuestId = reader.Int("guestId"),
                    StaffId = reader.NullableInt("staffId"),
                    Table = MapTable(reader, "tableId")
                };
                orders.Add(order.Id, order);
            }
        }

        if (orders.Count == 0)
        {
            return new List<Order>();
        }

        // The ids are integers from the database and can therefore safely go straight into the IN list.
        using (var command = CreateCommand(connection, null,
                   $"""
                    SELECT id, orderId, productId, quantity, customization, barNote
                    FROM OrderLine
                    WHERE orderId IN ({string.Join(", ", orders.Keys)})
                    ORDER BY id;
                    """))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                if (orders.TryGetValue(reader.Int("orderId"), out var order)
                    && products.TryGetValue(reader.Int("productId"), out var product))
                {
                    order.RestoreOrderLine(new OrderLine
                    {
                        Id = reader.Int("id"),
                        Quantity = reader.Int("quantity"),
                        Customization = reader.NullableString("customization"),
                        BarNote = reader.NullableString("barNote"),
                        Product = product
                    });
                }
            }
        }

        // Dictionary preserves insertion order, i.e. the ORDER BY of the query.
        return orders.Values.ToList();
    }

    private Table MapTable(SqliteDataReader reader, string idColumn) => new(this)
    {
        Id = reader.Int(idColumn),
        TableNumber = reader.Int("tableNumber"),
        Area = Enum.Parse<TableArea>(reader.String("area")),
        SeatCount = reader.Int("seatCount"),
        IsOpen = reader.Bool("isOpen"),
        QrCode = reader.String("qrCode")
    };

    private static Ingredient MapIngredient(SqliteDataReader reader, string idColumn) => new()
    {
        Id = reader.Int(idColumn),
        Name = reader.String("name"),
        StockQuantity = reader.Decimal("stockQuantity"),
        Unit = reader.String("unit"),
        MinimumThreshold = reader.Decimal("minimumThreshold")
    };

    /// <summary>Creates a command with named parameters. null is stored as SQL NULL.</summary>
    internal static SqliteCommand CreateCommand(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string sql,
        params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }
}

/// <summary>Short helpers for reading columns by name.</summary>
internal static class SqliteDataReaderExtensions
{
    public static int Int(this SqliteDataReader reader, string column) => reader.GetInt32(reader.GetOrdinal(column));

    public static decimal Decimal(this SqliteDataReader reader, string column) => reader.GetDecimal(reader.GetOrdinal(column));

    public static string String(this SqliteDataReader reader, string column) => reader.GetString(reader.GetOrdinal(column));

    public static bool Bool(this SqliteDataReader reader, string column) => reader.GetBoolean(reader.GetOrdinal(column));

    public static string? NullableString(this SqliteDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }

    public static int? NullableInt(this SqliteDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetInt32(ordinal);
    }
}
