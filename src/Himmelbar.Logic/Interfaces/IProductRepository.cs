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

    // ----------------------------------------------------------------------------------------
    // Added for the Should Have "Menukort og priser" - not yet in the class diagram.
    // ----------------------------------------------------------------------------------------

    /// <summary>
    /// Saves changes to an existing product (name, description, price, category, alcohol, visibility and
    /// the Cocktail/UnitItem details). Stock is not changed here - that happens through IStockRepository.
    /// Returns false if the product does not exist.
    /// </summary>
    bool UpdateProduct(Product product);

    /// <summary>
    /// Replaces a cocktail's recipe (instructions and all lines) with <paramref name="recipe"/>.
    /// Creates the recipe if the cocktail has none yet. Recipe.CocktailId must be set.
    /// </summary>
    bool UpdateRecipe(Recipe recipe);
}
