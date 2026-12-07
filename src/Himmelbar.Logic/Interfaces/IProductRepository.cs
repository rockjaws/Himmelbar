using Himmelbar.Logic.Models;

namespace Himmelbar.Logic.Interfaces;

/// <summary>
/// Repository for the menu (IProductRepository in the class diagram).
/// Realized by SqlDatabaseHandler in the API project.
/// </summary>
public interface IProductRepository
{
    /// <summary>Gets all products. Cocktails are returned with their recipe and ingredients.</summary>
    List<Product> GetAllProducts();

    /// <summary>Saves a new product (Cocktail or UnitItem) and sets the product's Id.</summary>
    bool SaveProduct(Product product);

    /// <summary>Gets the recipe for a cocktail. Returns null if the cocktail has no recipe.</summary>
    Recipe? GetRecipeByCocktailId(int cocktailId);

    /// <summary>Saves a new recipe with all its lines. Recipe.CocktailId must be set.</summary>
    bool SaveRecipe(Recipe recipe);
}
