using Himmelbar.Shared.Enums;

namespace Himmelbar.Shared.Dtos;

// DTOs for the owner's menu administration (Should Have "Menukort og priser").

/// <summary>One line of a cocktail recipe: how much of an ingredient goes into one drink.</summary>
public record RecipeLineDto(int IngredientId, string IngredientName, decimal Amount, string Unit);

/// <summary>
/// A product with every detail the owner can edit. Cocktail fields (GlassType, PreparationTimeMinutes,
/// Instructions, RecipeLines) are only used for cocktails/mocktails; MinimumThreshold and StockQuantity
/// only for unit items.
/// </summary>
public record AdminProductDto(
    int Id,
    string Name,
    string Description,
    decimal Price,
    ProductCategory Category,
    bool ContainsAlcohol,
    bool IsActive,
    string? GlassType,
    int? PreparationTimeMinutes,
    string? Instructions,
    IReadOnlyList<RecipeLineDto> RecipeLines,
    int? StockQuantity,
    int? MinimumThreshold);

/// <summary>A recipe line in a save request (the ingredient's unit is used).</summary>
public record RecipeLineRequest(int IngredientId, decimal Amount);

/// <summary>
/// Creates or updates a product. For cocktails/mocktails the recipe is required; for unit items
/// StartingStock is only used when the product is created (stock is changed on the stock page afterwards).
/// </summary>
public record SaveProductRequest(
    string Name,
    string Description,
    decimal Price,
    ProductCategory Category,
    bool ContainsAlcohol,
    bool IsActive,
    string? GlassType,
    int? PreparationTimeMinutes,
    string? Instructions,
    IReadOnlyList<RecipeLineRequest>? RecipeLines,
    int? StartingStock,
    int? MinimumThreshold);

/// <summary>Shows or hides a product on the guests' menu.</summary>
public record SetProductActiveRequest(bool IsActive);
