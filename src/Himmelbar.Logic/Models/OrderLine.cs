namespace Himmelbar.Logic.Models;

/// <summary>
/// One line of an order: a product, a quantity and an optional customization/note for the bar
/// (OrderLine in the class diagram, composed by Order).
/// </summary>
public class OrderLine
{
    public int Id { get; set; }
    public int Quantity { get; set; }

    /// <summary>Customization of the drink, e.g. "extra ice" ("Tilpasning og allergener" is Could Have).</summary>
    public string? Customization { get; set; }

    /// <summary>Short note to the bar.</summary>
    public string? BarNote { get; set; }

    /// <summary>The product this line orders (association "includes" 0..* → 1).</summary>
    public required Product Product { get; set; }

    /// <summary>Price of the line: unit price times quantity.</summary>
    public decimal CalculateLinePrice() => Product.Price * Quantity;

    /// <summary>
    /// Deducts the line's consumption from stock. Polymorphic call: a Cocktail deducts ingredients
    /// through its recipe, a UnitItem deducts pieces directly.
    /// </summary>
    public bool DeductFromStock() => Product.ReduceStock(Quantity);
}
