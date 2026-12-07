namespace Himmelbar.Logic.Models;

/// <summary>
/// A raw ingredient in stock, e.g. white rum or lime juice (Ingredient in the class diagram).
/// Stock is a decimal because ingredients are measured in e.g. cl.
/// The methods only change the object in memory; SqlDatabaseHandler.UpdateStockTransaction is what
/// writes the new stock levels to the database inside a transaction.
/// </summary>
public class Ingredient
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal StockQuantity { get; set; }

    /// <summary>Unit of StockQuantity, e.g. "cl" or "stk". Must match the unit used in recipe lines.</summary>
    public string Unit { get; set; } = string.Empty;

    /// <summary>Low-stock threshold (used by "Udsolgt og lav beholdning", which is Could Have).</summary>
    public decimal MinimumThreshold { get; set; }

    /// <summary>Is the stock at or below the minimum threshold? Shown as a warning on the staff app's stock page.</summary>
    public bool IsBelowMinimum => StockQuantity <= MinimumThreshold;

    /// <summary>Is there at least <paramref name="requiredAmount"/> in stock?</summary>
    public bool HasSufficientStock(decimal requiredAmount) => StockQuantity >= requiredAmount;

    /// <summary>
    /// Deducts <paramref name="amount"/> from stock. Returns false and changes nothing if
    /// the stock would become negative.
    /// </summary>
    public bool DeductStock(decimal amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Mængden kan ikke være negativ.");
        }

        if (!HasSufficientStock(amount))
        {
            return false;
        }

        StockQuantity -= amount;
        return true;
    }

    /// <summary>Adds <paramref name="amount"/> to stock, e.g. when a delivery arrives.</summary>
    public void AddStock(decimal amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Mængden kan ikke være negativ.");
        }

        StockQuantity += amount;
    }
}
