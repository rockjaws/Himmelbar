namespace Himmelbar.Api.Data;

/// <summary>
/// The SQL schema for the 11 tables in the ER diagram (Guest, Staff, Table, Order, OrderLine,
/// Product, Cocktail, UnitItem, Recipe, RecipeLine, Ingredient).
///
/// Notes on SQLite:
/// - "INT PRIMARY KEY" from the ER diagram is written as "INTEGER PRIMARY KEY", because only that exact
///   spelling makes SQLite generate ids automatically.
/// - AUTOINCREMENT guarantees ids are never reused, which keeps order numbers unique after deletions.
/// - "Order" and "Table" are reserved words in SQL and must therefore be quoted.
/// - DECIMAL and BIT are accepted by SQLite and stored with numeric type affinity.
/// - The CHECK constraints are a last line of defence: the database refuses negative stock even if
///   the application logic should ever fail (FURPS+: Reliability).
/// </summary>
internal static class DatabaseSchema
{
    public const string CreateTables =
        """
        CREATE TABLE IF NOT EXISTS Guest (
            id              INTEGER PRIMARY KEY AUTOINCREMENT,
            name            VARCHAR(100) NOT NULL,
            phoneNumber     VARCHAR(20)  NOT NULL UNIQUE
        );

        -- phoneNumber was added for "Brugere og roller" (staff log in with mobile number + code).
        -- It is unique through the index UX_Staff_phoneNumber (created in DatabaseInitializer, because
        -- older databases get the column through ALTER TABLE, which cannot add UNIQUE).
        CREATE TABLE IF NOT EXISTS Staff (
            id              INTEGER PRIMARY KEY AUTOINCREMENT,
            name            VARCHAR(100) NOT NULL,
            phoneNumber     VARCHAR(20)  NULL,
            role            VARCHAR(20)  NOT NULL
        );

        CREATE TABLE IF NOT EXISTS "Table" (
            id              INTEGER PRIMARY KEY AUTOINCREMENT,
            tableNumber     INT          NOT NULL UNIQUE,
            area            VARCHAR(20)  NOT NULL,
            seatCount       INT          NOT NULL CHECK (seatCount > 0),
            isOpen          BIT          NOT NULL DEFAULT 1,
            qrCode          VARCHAR(100) NOT NULL UNIQUE
        );

        CREATE TABLE IF NOT EXISTS "Order" (
            id                  INTEGER PRIMARY KEY AUTOINCREMENT,
            orderNumber         VARCHAR(30) NOT NULL UNIQUE,
            createdAt           DATETIME    NOT NULL,
            status              VARCHAR(20) NOT NULL,
            isIdCheckRequired   BIT         NOT NULL DEFAULT 0,
            guestId             INT         NOT NULL REFERENCES Guest(id),
            tableId             INT         NOT NULL REFERENCES "Table"(id),
            staffId             INT         NULL     REFERENCES Staff(id)
        );

        CREATE TABLE IF NOT EXISTS Product (
            id                  INTEGER PRIMARY KEY AUTOINCREMENT,
            name                VARCHAR(100)  NOT NULL,
            description         VARCHAR(500)  NOT NULL DEFAULT '',
            price               DECIMAL(10,2) NOT NULL CHECK (price >= 0),
            category            VARCHAR(20)   NOT NULL,
            containsAlcohol     BIT           NOT NULL DEFAULT 0,
            -- isActive was added for "Menukort og priser": hidden products stay in the table, because
            -- old order lines still refer to them.
            isActive            BIT           NOT NULL DEFAULT 1
        );

        CREATE TABLE IF NOT EXISTS OrderLine (
            id                  INTEGER PRIMARY KEY AUTOINCREMENT,
            quantity            INT          NOT NULL CHECK (quantity > 0),
            customization       VARCHAR(255) NULL,
            barNote             VARCHAR(255) NULL,
            orderId             INT          NOT NULL REFERENCES "Order"(id) ON DELETE CASCADE,
            productId           INT          NOT NULL REFERENCES Product(id)
        );

        -- Subtype tables for the inheritance Product → Cocktail / UnitItem.
        -- productId is both primary key and foreign key, which gives a fixed one-to-one link.
        CREATE TABLE IF NOT EXISTS Cocktail (
            productId               INTEGER PRIMARY KEY REFERENCES Product(id) ON DELETE CASCADE,
            glassType               VARCHAR(50) NOT NULL,
            preparationTimeMinutes  INT         NOT NULL CHECK (preparationTimeMinutes >= 0)
        );

        CREATE TABLE IF NOT EXISTS UnitItem (
            productId           INTEGER PRIMARY KEY REFERENCES Product(id) ON DELETE CASCADE,
            stockQuantity       INT NOT NULL CHECK (stockQuantity >= 0),
            minimumThreshold    INT NOT NULL DEFAULT 0 CHECK (minimumThreshold >= 0)
        );

        CREATE TABLE IF NOT EXISTS Ingredient (
            id                  INTEGER PRIMARY KEY AUTOINCREMENT,
            name                VARCHAR(100)  NOT NULL UNIQUE,
            stockQuantity       DECIMAL(10,2) NOT NULL CHECK (stockQuantity >= 0),
            unit                VARCHAR(20)   NOT NULL,
            minimumThreshold    DECIMAL(10,2) NOT NULL DEFAULT 0 CHECK (minimumThreshold >= 0)
        );

        CREATE TABLE IF NOT EXISTS Recipe (
            id                  INTEGER PRIMARY KEY AUTOINCREMENT,
            instructions        VARCHAR(1000) NOT NULL DEFAULT '',
            cocktailId          INT           NOT NULL UNIQUE REFERENCES Cocktail(productId) ON DELETE CASCADE
        );

        CREATE TABLE IF NOT EXISTS RecipeLine (
            id                  INTEGER PRIMARY KEY AUTOINCREMENT,
            amount              DECIMAL(10,2) NOT NULL CHECK (amount > 0),
            unit                VARCHAR(20)   NOT NULL,
            recipeId            INT           NOT NULL REFERENCES Recipe(id) ON DELETE CASCADE,
            ingredientId        INT           NOT NULL REFERENCES Ingredient(id)
        );

        -- Indexes for the most frequent lookups: a guest's order history, the bar's active orders
        -- and loading order lines.
        CREATE INDEX IF NOT EXISTS IX_Order_guestId       ON "Order"(guestId);
        CREATE INDEX IF NOT EXISTS IX_Order_status        ON "Order"(status);
        CREATE INDEX IF NOT EXISTS IX_OrderLine_orderId   ON OrderLine(orderId);
        CREATE INDEX IF NOT EXISTS IX_RecipeLine_recipeId ON RecipeLine(recipeId);
        """;
}
