using Himmelbar.Shared.Enums;

namespace Himmelbar.Logic.Models;

/// <summary>
/// Abstract superclass for everything on the menu ({abstract} Product in the class diagram).
/// Specialised into Cocktail (mixed by recipe) and UnitItem (sold per piece).
/// Stock logic is polymorphic: each subclass knows how to check and deduct its own stock.
/// New products are created through ProductFactory (Factory pattern).
/// </summary>
public abstract class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public ProductCategory Category { get; set; }

    /// <summary>Does the product contain alcohol? Decides whether the order is flagged for an ID check when served.</summary>
    public bool ContainsAlcohol { get; set; }

    /// <summary>
    /// Is the product shown on the guests' menu? The owner hides products instead of deleting them,
    /// because old orders still refer to them (Should Have "Menukort og priser": "oprette, rette og skjule").
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Can <paramref name="requestedQuantity"/> pieces be made/sold with the current stock?</summary>
    public abstract bool IsAvailable(int requestedQuantity);

    /// <summary>Deducts <paramref name="quantity"/> pieces from stock. Returns false and changes nothing if stock is short.</summary>
    public abstract bool ReduceStock(int quantity);
}
