using Himmelbar.Logic.Models;
using Himmelbar.Logic.Services;
using Himmelbar.Shared.Enums;

namespace Himmelbar.Logic.Tests.Services;

/// <summary>Tests of the Factory pattern: the category decides the subclass.</summary>
public class ProductFactoryTests
{
    private readonly ProductFactory _factory = new();

    [Theory]
    [InlineData(ProductCategory.Cocktail)]
    [InlineData(ProductCategory.Mocktail)]
    public void CreateProduct_MixedDrinkCategories_CreateCocktail(ProductCategory category)
    {
        var product = _factory.CreateProduct(category, "Mojito", "Frisk", 95m, true);

        Assert.IsType<Cocktail>(product);
    }

    [Theory]
    [InlineData(ProductCategory.Beer)]
    [InlineData(ProductCategory.Wine)]
    [InlineData(ProductCategory.Snack)]
    public void CreateProduct_PieceCategories_CreateUnitItem(ProductCategory category)
    {
        var product = _factory.CreateProduct(category, "Pilsner", "33 cl", 45m, true);

        Assert.IsType<UnitItem>(product);
    }

    [Fact]
    public void CreateProduct_SetsCommonProperties()
    {
        var product = _factory.CreateProduct(ProductCategory.Wine, "  Rosé ", " Glas ", 75m, true);

        Assert.Equal("Rosé", product.Name);
        Assert.Equal("Glas", product.Description);
        Assert.Equal(75m, product.Price);
        Assert.Equal(ProductCategory.Wine, product.Category);
        Assert.True(product.ContainsAlcohol);
    }

    [Fact]
    public void CreateProduct_InvalidInput_Throws()
    {
        Assert.Throws<ArgumentException>(() => _factory.CreateProduct(ProductCategory.Beer, " ", "", 45m, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => _factory.CreateProduct(ProductCategory.Beer, "Øl", "", -1m, true));
    }
}
