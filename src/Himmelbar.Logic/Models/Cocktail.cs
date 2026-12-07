namespace Himmelbar.Logic.Models;

/// <summary>
/// A mixed drink - both cocktails and mocktails (Cocktail in the class diagram).
/// Stock is managed through the recipe: selling one cocktail deducts every ingredient in the recipe.
/// </summary>
public class Cocktail : Product
{
    public string GlassType { get; set; } = string.Empty;
    public int PreparationTimeMinutes { get; set; }

    /// <summary>The recipe the cocktail is mixed by (association "mixed using" 1 → 1).</summary>
    public Recipe? Recipe { get; set; }

    /// <summary>Without a recipe the system cannot guarantee stock, so the cocktail counts as unavailable.</summary>
    public override bool IsAvailable(int requestedQuantity) =>
        Recipe is not null && Recipe.HasSufficientIngredients(requestedQuantity);

    public override bool ReduceStock(int quantity) =>
        Recipe is not null && Recipe.DeductConsumption(quantity);
}
