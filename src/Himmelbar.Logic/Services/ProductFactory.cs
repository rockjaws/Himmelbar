using Himmelbar.Logic.Models;
using Himmelbar.Shared.Enums;

namespace Himmelbar.Logic.Services;

/// <summary>
/// Factory pattern (ProductFactory in the class diagram): creation of products happens in one place.
/// The category decides whether a Cocktail (mixed by recipe) or a UnitItem (sold per piece) is created,
/// so the rest of the system does not need to know the subclasses.
/// </summary>
public class ProductFactory
{
    public Product CreateProduct(ProductCategory category, string name, string description, decimal price, bool containsAlcohol)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Produktet skal have et navn.", nameof(name));
        }

        if (price < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(price), "Prisen kan ikke være negativ.");
        }

        Product product = category switch
        {
            // Cocktails and mocktails are mixed by a recipe.
            ProductCategory.Cocktail or ProductCategory.Mocktail => new Cocktail(),
            // Beer, wine and snacks have their own stock per piece.
            ProductCategory.Beer or ProductCategory.Wine or ProductCategory.Snack => new UnitItem(),
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Ukendt produktkategori.")
        };

        product.Category = category;
        product.Name = name.Trim();
        product.Description = description?.Trim() ?? string.Empty;
        product.Price = price;
        product.ContainsAlcohol = containsAlcohol;
        return product;
    }
}
