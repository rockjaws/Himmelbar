namespace Himmelbar.Logic.Models;

/// <summary>
/// An item with its own stock level, e.g. beer, wine by the glass or snacks (UnitItem in the class diagram).
/// Deducted directly per piece instead of through a recipe.
/// </summary>
public class UnitItem : Product
{
    public int StockQuantity { get; set; }

    /// <summary>Low-stock threshold (used by "Udsolgt og lav beholdning", which is Could Have).</summary>
    public int MinimumThreshold { get; set; }

    /// <summary>Is the stock at or below the minimum threshold? Shown as a warning on the staff app's stock page.</summary>
    public bool IsBelowMinimum => StockQuantity <= MinimumThreshold;

    public override bool IsAvailable(int requestedQuantity) => StockQuantity >= requestedQuantity;

    public override bool ReduceStock(int quantity)
    {
        if (quantity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Antallet kan ikke være negativt.");
        }

        if (!IsAvailable(quantity))
        {
            return false;
        }

        StockQuantity -= quantity;
        return true;
    }
}
