using Himmelbar.CustomerApp.Services;
using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Enums;

namespace Himmelbar.CustomerApp.Tests;

/// <summary>
/// Tests of the guest's cart, including reorder from a previous order (Should Have "Genbestilling").
/// </summary>
public class CartTests
{
    private static ProductDto Product(int id, string name, decimal price, bool isAvailable = true, bool containsAlcohol = false) =>
        new(id, name, "", price, ProductCategory.Cocktail, containsAlcohol, isAvailable, []);

    private static readonly ProductDto Mojito = Product(1, "Mojito", 95m, containsAlcohol: true);
    private static readonly ProductDto Chips = Product(2, "Chips", 30m);

    private static OrderDto PreviousOrder(params OrderLineDto[] lines) =>
        new(1, "100", DateTime.UtcNow, OrderStatus.Delivered, false, 204, TableArea.Rooftop, lines, 0m);

    private static OrderLineDto Line(int productId, string name, int quantity, decimal linePrice, string? barNote = null) =>
        new(productId, name, ProductCategory.Cocktail, quantity, linePrice, null, barNote);

    [Fact]
    public void Add_SameProductTwice_IncreasesQuantity()
    {
        var cart = new Cart();

        cart.Add(Mojito);
        cart.Add(Mojito);
        cart.Add(Chips);

        Assert.Equal(2, cart.Lines.Count);
        Assert.Equal(2, cart.QuantityOf(Mojito.Id));
        Assert.Equal(3, cart.ItemCount);
        Assert.Equal(220m, cart.Total);
        Assert.True(cart.ContainsAlcohol);
    }

    [Fact]
    public void Add_StopsAtTheMaximumPerLine()
    {
        var cart = new Cart();

        for (var i = 0; i < Cart.MaxQuantityPerLine + 5; i++)
        {
            cart.Add(Chips);
        }

        Assert.Equal(Cart.MaxQuantityPerLine, cart.QuantityOf(Chips.Id));
    }

    [Fact]
    public void SetQuantity_ZeroRemovesTheLine()
    {
        var cart = new Cart();
        cart.Add(Chips);

        cart.SetQuantity(Chips.Id, 0);

        Assert.True(cart.IsEmpty);
    }

    [Fact]
    public void SetNote_TrimsEmptyAndTooLongNotes()
    {
        var cart = new Cart();
        cart.Add(Mojito);

        cart.SetNote(Mojito.Id, "   ");
        Assert.Null(cart.Lines[0].BarNote);

        cart.SetNote(Mojito.Id, "  Ekstra is  ");
        Assert.Equal("Ekstra is", cart.Lines[0].BarNote);

        cart.SetNote(Mojito.Id, new string('x', Cart.MaxNoteLength + 10));
        Assert.Equal(Cart.MaxNoteLength, cart.Lines[0].BarNote!.Length);
    }

    [Fact]
    public void AddFromOrder_PutsThePreviousItemsInTheCart_WithTodaysPrices()
    {
        var cart = new Cart();
        var todaysMojito = Mojito with { Price = 99m }; // the price has changed since the order
        var order = PreviousOrder(Line(1, "Mojito", 2, 190m, "Ekstra is"), Line(2, "Chips", 1, 30m));

        var skipped = cart.AddFromOrder(order, [todaysMojito, Chips]);

        Assert.Empty(skipped);
        Assert.Equal(2, cart.QuantityOf(1));
        Assert.Equal(1, cart.QuantityOf(2));
        Assert.Equal(2 * 99m + 30m, cart.Total);
        Assert.Equal("Ekstra is", cart.Lines.Single(line => line.Product.Id == 1).BarNote);
    }

    [Fact]
    public void AddFromOrder_SkipsHiddenAndSoldOutProducts()
    {
        var cart = new Cart();
        var soldOutChips = Chips with { IsAvailable = false };
        var order = PreviousOrder(
            Line(1, "Mojito", 1, 95m),
            Line(2, "Chips", 1, 30m),
            Line(99, "Ugens cocktail", 1, 80m)); // no longer on the menu

        var skipped = cart.AddFromOrder(order, [Mojito, soldOutChips]);

        Assert.Equal(new[] { "Chips", "Ugens cocktail" }, skipped);
        Assert.Single(cart.Lines);
        Assert.Equal(1, cart.QuantityOf(Mojito.Id));
    }

    [Fact]
    public void AddFromOrder_MergesWithWhatIsAlreadyInTheCart()
    {
        var cart = new Cart();
        cart.Add(Mojito);

        cart.AddFromOrder(PreviousOrder(Line(1, "Mojito", 2, 190m)), [Mojito]);

        Assert.Single(cart.Lines);
        Assert.Equal(3, cart.QuantityOf(Mojito.Id));
    }

    [Fact]
    public void AddFromOrder_RespectsTheMaximumPerLine()
    {
        var cart = new Cart();

        cart.AddFromOrder(PreviousOrder(Line(2, "Chips", Cart.MaxQuantityPerLine, 600m)), [Chips]);
        cart.AddFromOrder(PreviousOrder(Line(2, "Chips", 5, 150m)), [Chips]);

        Assert.Equal(Cart.MaxQuantityPerLine, cart.QuantityOf(Chips.Id));
    }

    [Fact]
    public void Restore_IgnoresEmptyLines()
    {
        var cart = new Cart();

        cart.Restore([new CartLine { Product = Mojito, Quantity = 2 }, new CartLine { Product = Chips, Quantity = 0 }]);

        Assert.Single(cart.Lines);
    }
}
