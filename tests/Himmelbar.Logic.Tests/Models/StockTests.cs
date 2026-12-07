using Himmelbar.Logic.Models;
using Himmelbar.Logic.Tests.Fakes;

namespace Himmelbar.Logic.Tests.Models;

/// <summary>
/// Tests of the stock rules: Ingredient, Recipe, Cocktail, UnitItem and OrderLine
/// (core MVP item 3: automatic stock deduction at ingredient and unit level).
/// </summary>
public class StockTests
{
    [Fact]
    public void Ingredient_DeductStock_Insufficient_ReturnsFalseAndKeepsStock()
    {
        var lime = TestProducts.Ingredient("Limesaft", 2);

        Assert.False(lime.DeductStock(3));
        Assert.Equal(2, lime.StockQuantity);
    }

    [Fact]
    public void Ingredient_DeductStock_Exact_LeavesZero()
    {
        var lime = TestProducts.Ingredient("Limesaft", 3);

        Assert.True(lime.DeductStock(3));
        Assert.Equal(0, lime.StockQuantity);
    }

    [Fact]
    public void Ingredient_NegativeAmounts_Throw()
    {
        var lime = TestProducts.Ingredient("Limesaft", 3);

        Assert.Throws<ArgumentOutOfRangeException>(() => lime.DeductStock(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => lime.AddStock(-1));
    }

    [Fact]
    public void RecipeLine_CalculateConsumption_MultipliesByDrinkQuantity()
    {
        var line = new RecipeLine { Ingredient = TestProducts.Ingredient("Rom", 100), Amount = 5, Unit = "cl" };

        Assert.Equal(15, line.CalculateConsumption(3));
    }

    [Fact]
    public void Cocktail_ReduceStock_DeductsEveryIngredientInTheRecipe()
    {
        var rum = TestProducts.Ingredient("Hvid rom", 100);
        var lime = TestProducts.Ingredient("Limesaft", 100);
        var mojito = TestProducts.Mojito(rum, lime);

        Assert.True(mojito.ReduceStock(2));

        Assert.Equal(90, rum.StockQuantity);  // 2 × 5 cl
        Assert.Equal(94, lime.StockQuantity); // 2 × 3 cl
    }

    [Fact]
    public void Cocktail_ReduceStock_OneIngredientShort_ChangesNothing()
    {
        var rum = TestProducts.Ingredient("Hvid rom", 100);
        var lime = TestProducts.Ingredient("Limesaft", 5); // enough for 1 mojito, not 2
        var mojito = TestProducts.Mojito(rum, lime);

        Assert.False(mojito.IsAvailable(2));
        Assert.False(mojito.ReduceStock(2));

        // All or nothing: the rum must not have been deducted either.
        Assert.Equal(100, rum.StockQuantity);
        Assert.Equal(5, lime.StockQuantity);
    }

    [Fact]
    public void Cocktail_WithoutRecipe_IsNotAvailable()
    {
        var cocktail = new Cocktail { Name = "Ukendt" };

        Assert.False(cocktail.IsAvailable(1));
        Assert.False(cocktail.ReduceStock(1));
    }

    [Fact]
    public void SharedIngredient_AcrossDifferentCocktails_IsDeductedCumulatively()
    {
        // Mojito and Virgin Mojito both use lime. With 9 cl lime there is enough for 3 drinks in total.
        var rum = TestProducts.Ingredient("Hvid rom", 100);
        var lime = TestProducts.Ingredient("Limesaft", 9);
        var lines = new[]
        {
            new OrderLine { Product = TestProducts.Mojito(rum, lime), Quantity = 2 },
            new OrderLine { Product = TestProducts.VirginMojito(lime), Quantity = 2 }
        };

        Assert.True(lines[0].DeductFromStock());  // uses 6 cl → 3 cl left
        Assert.False(lines[1].DeductFromStock()); // needs 6 cl, only 3 left
        Assert.Equal(3, lime.StockQuantity);
    }

    [Fact]
    public void UnitItem_ReduceStock_DeductsPerPiece()
    {
        var beer = TestProducts.Beer(stock: 3);

        Assert.True(beer.ReduceStock(3));
        Assert.Equal(0, beer.StockQuantity);
        Assert.False(beer.IsAvailable(1));
        Assert.False(beer.ReduceStock(1));
    }

    [Fact]
    public void OrderLine_CalculateLinePrice_IsPriceTimesQuantity()
    {
        var line = new OrderLine { Product = TestProducts.Beer(price: 45m), Quantity = 3 };

        Assert.Equal(135m, line.CalculateLinePrice());
    }
}
