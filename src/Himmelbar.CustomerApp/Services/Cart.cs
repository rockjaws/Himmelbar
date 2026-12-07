using Himmelbar.Shared.Dtos;

namespace Himmelbar.CustomerApp.Services;

/// <summary>
/// The guest's cart (wireframe "Bestilling"): the chosen items, quantities and notes for the bar
/// before the order is sent. Lives in the guest's browser session until the order is placed.
/// </summary>
public sealed class Cart
{
    public const int MaxQuantityPerLine = 20; // Same limit as Order.MaxQuantityPerLine in the API.
    public const int MaxNoteLength = 255;

    private readonly List<CartLine> _lines = new();

    public IReadOnlyList<CartLine> Lines => _lines;

    /// <summary>Total number of items, shown as a badge on the cart icon (Nielsen: Visibility of system status).</summary>
    public int ItemCount => _lines.Sum(line => line.Quantity);

    public decimal Total => _lines.Sum(line => line.Product.Price * line.Quantity);

    public bool IsEmpty => _lines.Count == 0;

    public bool ContainsAlcohol => _lines.Any(line => line.Product.ContainsAlcohol);

    public int QuantityOf(int productId) => _lines.FirstOrDefault(line => line.Product.Id == productId)?.Quantity ?? 0;

    public void Add(ProductDto product)
    {
        var line = _lines.FirstOrDefault(line => line.Product.Id == product.Id);
        if (line is null)
        {
            _lines.Add(new CartLine { Product = product, Quantity = 1 });
        }
        else if (line.Quantity < MaxQuantityPerLine)
        {
            line.Quantity++;
        }
    }

    /// <summary>Sets the quantity of a line. 0 or less removes the line.</summary>
    public void SetQuantity(int productId, int quantity)
    {
        var line = _lines.FirstOrDefault(line => line.Product.Id == productId);
        if (line is null)
        {
            return;
        }

        if (quantity <= 0)
        {
            _lines.Remove(line);
        }
        else
        {
            line.Quantity = Math.Min(quantity, MaxQuantityPerLine);
        }
    }

    public void Remove(int productId) => _lines.RemoveAll(line => line.Product.Id == productId);

    public void SetNote(int productId, string? note)
    {
        var line = _lines.FirstOrDefault(line => line.Product.Id == productId);
        if (line is not null)
        {
            line.BarNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(note.Trim().Length, MaxNoteLength)];
        }
    }

    public void Clear() => _lines.Clear();

    /// <summary>
    /// Reorder (Should Have "Genbestilling"): puts the lines of a previous order back in the cart, using the
    /// current menu so prices are today's. Products that are no longer on the menu or are sold out are
    /// skipped, and their names are returned so the guest can be told. Bar notes are kept.
    /// Exact stock is checked again by the API when the order is placed.
    /// </summary>
    public IReadOnlyList<string> AddFromOrder(OrderDto order, IReadOnlyList<ProductDto> currentMenu)
    {
        var menuById = currentMenu.ToDictionary(product => product.Id);
        var skipped = new List<string>();

        foreach (var orderLine in order.Lines)
        {
            if (!menuById.TryGetValue(orderLine.ProductId, out var product) || !product.IsAvailable)
            {
                skipped.Add(orderLine.ProductName);
                continue;
            }

            var line = _lines.FirstOrDefault(line => line.Product.Id == product.Id);
            if (line is null)
            {
                line = new CartLine { Product = product, Quantity = 0 };
                _lines.Add(line);
            }

            line.Quantity = Math.Min(line.Quantity + orderLine.Quantity, MaxQuantityPerLine);
            line.BarNote ??= orderLine.BarNote;
        }

        return skipped;
    }

    /// <summary>Restores the cart from the browser's session storage.</summary>
    public void Restore(IEnumerable<CartLine> lines)
    {
        _lines.Clear();
        _lines.AddRange(lines.Where(line => line.Quantity > 0));
    }
}

/// <summary>One line in the cart. A plain class so it can be stored as JSON in the browser.</summary>
public sealed class CartLine
{
    public required ProductDto Product { get; set; }
    public int Quantity { get; set; }
    public string? BarNote { get; set; }
}
