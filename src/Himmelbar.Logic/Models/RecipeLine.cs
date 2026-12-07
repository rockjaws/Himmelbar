namespace Himmelbar.Logic.Models;

/// <summary>
/// One line of a recipe: how much of one ingredient is used for one drink
/// (RecipeLine in the class diagram, composed by Recipe).
/// </summary>
public class RecipeLine
{
    public int Id { get; set; }

    /// <summary>Amount for one drink, in <see cref="Unit"/>.</summary>
    public decimal Amount { get; set; }

    public string Unit { get; set; } = string.Empty;

    /// <summary>The ingredient this line uses (association "uses" 0..* → 1).</summary>
    public required Ingredient Ingredient { get; set; }

    /// <summary>Total consumption when making <paramref name="drinkQuantity"/> drinks.</summary>
    public decimal CalculateConsumption(int drinkQuantity) => Amount * drinkQuantity;
}
