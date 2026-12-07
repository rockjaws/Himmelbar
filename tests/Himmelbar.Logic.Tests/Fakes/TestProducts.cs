using Himmelbar.Logic.Models;
using Himmelbar.Shared.Enums;

namespace Himmelbar.Logic.Tests.Fakes;

/// <summary>Small factory methods for products used in the tests.</summary>
internal static class TestProducts
{
    public static UnitItem Beer(int stock = 10, decimal price = 45m) => new()
    {
        Id = 100,
        Name = "Pilsner",
        Category = ProductCategory.Beer,
        Price = price,
        ContainsAlcohol = true,
        StockQuantity = stock
    };

    public static UnitItem Chips(int stock = 10, decimal price = 30m) => new()
    {
        Id = 101,
        Name = "Chips",
        Category = ProductCategory.Snack,
        Price = price,
        ContainsAlcohol = false,
        StockQuantity = stock
    };

    /// <summary>A mojito using 5 cl rum and 3 cl lime per drink, sharing the given ingredient objects.</summary>
    public static Cocktail Mojito(Ingredient rum, Ingredient lime, decimal price = 95m)
    {
        var recipe = new Recipe { Id = 1, CocktailId = 1 };
        recipe.RecipeLines.Add(new RecipeLine { Ingredient = rum, Amount = 5, Unit = "cl" });
        recipe.RecipeLines.Add(new RecipeLine { Ingredient = lime, Amount = 3, Unit = "cl" });

        return new Cocktail
        {
            Id = 1,
            Name = "Mojito",
            Category = ProductCategory.Cocktail,
            Price = price,
            ContainsAlcohol = true,
            Recipe = recipe
        };
    }

    /// <summary>A virgin mojito using 3 cl lime per drink.</summary>
    public static Cocktail VirginMojito(Ingredient lime, decimal price = 65m)
    {
        var recipe = new Recipe { Id = 2, CocktailId = 2 };
        recipe.RecipeLines.Add(new RecipeLine { Ingredient = lime, Amount = 3, Unit = "cl" });

        return new Cocktail
        {
            Id = 2,
            Name = "Virgin Mojito",
            Category = ProductCategory.Mocktail,
            Price = price,
            ContainsAlcohol = false,
            Recipe = recipe
        };
    }

    public static Ingredient Ingredient(string name, decimal stock) => new()
    {
        Id = name.GetHashCode(),
        Name = name,
        StockQuantity = stock,
        Unit = "cl"
    };
}
