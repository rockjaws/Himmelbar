using Himmelbar.Shared.Enums;

namespace Himmelbar.Shared.Dtos;

// DTOs for manual stock adjustment (Should Have "Manuel lagerregulering").

/// <summary>An ingredient with its stock level. IsLow is true at or below the minimum threshold.</summary>
public record IngredientStockDto(int Id, string Name, decimal StockQuantity, string Unit, decimal MinimumThreshold, bool IsLow);

/// <summary>A unit item (beer, wine, snack) with its stock level. IsLow is true at or below the minimum threshold.</summary>
public record UnitItemStockDto(int ProductId, string Name, ProductCategory Category, int StockQuantity, int MinimumThreshold, bool IsActive, bool IsLow);

/// <summary>The whole stock as shown on the staff app's stock page.</summary>
public record StockOverviewDto(IReadOnlyList<IngredientStockDto> Ingredients, IReadOnlyList<UnitItemStockDto> UnitItems);

/// <summary>A manual stock adjustment: delivery (+), waste (−) or count (= new stock level).</summary>
public record StockAdjustmentRequest(StockAdjustmentType Type, decimal Quantity);

/// <summary>The owner adds a new ingredient, e.g. for a new cocktail on the menu.</summary>
public record CreateIngredientRequest(string Name, string Unit, decimal StockQuantity, decimal MinimumThreshold);
