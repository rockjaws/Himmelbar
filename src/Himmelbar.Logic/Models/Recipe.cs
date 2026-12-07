namespace Himmelbar.Logic.Models;

/// <summary>
/// The recipe a cocktail is mixed by (Recipe in the class diagram).
/// Composed of one or more recipe lines, each pointing to an ingredient.
/// The recipe is what makes it possible to deduct stock at ingredient level.
/// </summary>
public class Recipe
{
    public int Id { get; set; }
    public string Instructions { get; set; } = string.Empty;

    /// <summary>The cocktail this recipe belongs to (foreign key cocktailId in the ER diagram).</summary>
    public int CocktailId { get; set; }

    public List<RecipeLine> RecipeLines { get; } = new();

    /// <summary>
    /// Are there enough ingredients for <paramref name="drinkQuantity"/> drinks?
    /// Consumption is summed per ingredient, so this also works if the same ingredient
    /// appears on several lines of the recipe.
    /// </summary>
    public bool HasSufficientIngredients(int drinkQuantity)
    {
        return RecipeLines
            .GroupBy(line => line.Ingredient)
            .All(group => group.Key.HasSufficientStock(group.Sum(line => line.CalculateConsumption(drinkQuantity))));
    }

    /// <summary>
    /// Deducts the consumption for <paramref name="drinkQuantity"/> drinks from the ingredients.
    /// All or nothing: if just one ingredient is short, nothing changes and false is returned.
    /// </summary>
    public bool DeductConsumption(int drinkQuantity)
    {
        if (!HasSufficientIngredients(drinkQuantity))
        {
            return false;
        }

        foreach (var line in RecipeLines)
        {
            line.Ingredient.DeductStock(line.CalculateConsumption(drinkQuantity));
        }

        return true;
    }
}
