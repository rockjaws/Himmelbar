using Himmelbar.Shared.Enums;

namespace Himmelbar.Shared.Dtos;

/// <summary>
/// A product on the menu.
/// IsAvailable is calculated from stock (Product.isAvailable), so sold-out items can be disabled in the menu.
/// Ingredients contains the names of a cocktail's ingredients (empty for unit items).
/// </summary>
public record ProductDto(
    int Id,
    string Name,
    string Description,
    decimal Price,
    ProductCategory Category,
    bool ContainsAlcohol,
    bool IsAvailable,
    IReadOnlyList<string> Ingredients);

/// <summary>Response to a stock check (IStockRepository.checkStockAvailability).</summary>
public record StockAvailabilityDto(int ProductId, int Quantity, bool IsAvailable);
