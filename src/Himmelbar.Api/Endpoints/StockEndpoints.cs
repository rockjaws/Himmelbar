using Himmelbar.Api.Services;
using Himmelbar.Logic.Interfaces;
using Himmelbar.Logic.Models;
using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Enums;

namespace Himmelbar.Api.Endpoints;

/// <summary>
/// Endpoints for manual stock adjustment (Should Have "Manuel lagerregulering"): staff register
/// deliveries, shrinkage/waste and stock counts so the stock in the system matches reality.
/// </summary>
public static class StockEndpoints
{
    // Upper limit for one registration, to catch typos such as an extra zero.
    private const decimal MaxQuantity = 100_000;

    public static void MapStockEndpoints(this IEndpointRouteBuilder app)
    {
        var stock = app.MapGroup("/api/stock").WithTags("Lager").RequireStaffKey().RequireStaff(staff => staff.CanAdjustStock());
        stock.MapGet("/", GetOverview);
        stock.MapPost("/ingredients/{ingredientId:int}/adjust", AdjustIngredient);
        stock.MapPost("/unit-items/{productId:int}/adjust", AdjustUnitItem);

        // New ingredients are part of building the menu, so only the owner may create them.
        var ingredients = app.MapGroup("/api/stock").WithTags("Lager").RequireStaffKey().RequireStaff(staff => staff.CanManageMenu());
        ingredients.MapPost("/ingredients", CreateIngredient);
    }

    /// <summary>All ingredients and unit items with their stock and a low-stock flag.</summary>
    private static IResult GetOverview(IStockRepository stockRepository, IProductRepository productRepository) =>
        Results.Ok(new StockOverviewDto(
            stockRepository.GetAllIngredients().Select(ingredient => ingredient.ToStockDto()).ToList(),
            productRepository.GetAllProducts().OfType<UnitItem>().Select(unitItem => unitItem.ToStockDto()).ToList()));

    private static IResult AdjustIngredient(int ingredientId, StockAdjustmentRequest request, HttpContext httpContext,
        IStockRepository stockRepository)
    {
        if (ValidateQuantity(request) is { } error)
        {
            return error;
        }

        var ingredient = stockRepository.GetIngredientById(ingredientId);
        if (ingredient is null)
        {
            return ApiErrors.NotFound("Ingrediensen findes ikke.");
        }

        bool saved;
        if (request.Type == StockAdjustmentType.Count)
        {
            // A count replaces the stock with what is physically on the shelf.
            saved = stockRepository.UpdateIngredientStock(ingredientId, request.Quantity);
        }
        else
        {
            var amount = request.Type == StockAdjustmentType.Delivery ? request.Quantity : -request.Quantity;

            // The domain rule (Staff.adjustStock) gives a clear message if waste exceeds the stock...
            try
            {
                httpContext.CurrentStaff().AdjustStock(ingredient, amount);
            }
            catch (InvalidOperationException ex)
            {
                return ApiErrors.Conflict(ex.Message);
            }

            // ...and the atomic update saves it without clashing with orders placed at the same moment.
            saved = stockRepository.AdjustIngredientStock(ingredientId, amount);
        }

        if (!saved)
        {
            return ApiErrors.Conflict("Lagerbeholdningen er ændret i mellemtiden. Opdater siden og prøv igen.");
        }

        return Results.Ok(stockRepository.GetIngredientById(ingredientId)!.ToStockDto());
    }

    private static IResult AdjustUnitItem(int productId, StockAdjustmentRequest request,
        IStockRepository stockRepository, IProductRepository productRepository)
    {
        if (ValidateQuantity(request) is { } error)
        {
            return error;
        }

        if (request.Quantity != decimal.Truncate(request.Quantity))
        {
            return ApiErrors.BadRequest("Stykvarer registreres i hele stk.");
        }

        if (productRepository.GetAllProducts().OfType<UnitItem>().FirstOrDefault(item => item.Id == productId) is not { } unitItem)
        {
            return ApiErrors.NotFound("Varen findes ikke.");
        }

        var quantity = (int)request.Quantity;
        var saved = request.Type switch
        {
            StockAdjustmentType.Count => stockRepository.UpdateUnitItemStock(productId, quantity),
            StockAdjustmentType.Delivery => stockRepository.AdjustUnitItemStock(productId, quantity),
            _ => stockRepository.AdjustUnitItemStock(productId, -quantity)
        };

        if (!saved)
        {
            return request.Type == StockAdjustmentType.Waste
                ? ApiErrors.Conflict($"Der er kun {unitItem.StockQuantity} stk. {unitItem.Name} på lager.")
                : ApiErrors.Conflict("Lagerbeholdningen kunne ikke opdateres. Opdater siden og prøv igen.");
        }

        var updated = productRepository.GetAllProducts().OfType<UnitItem>().First(item => item.Id == productId);
        return Results.Ok(updated.ToStockDto());
    }

    private static IResult CreateIngredient(CreateIngredientRequest request, IStockRepository stockRepository)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 100)
        {
            return ApiErrors.BadRequest("Indtast ingrediensens navn (højst 100 tegn).");
        }

        if (string.IsNullOrWhiteSpace(request.Unit) || request.Unit.Trim().Length > 20)
        {
            return ApiErrors.BadRequest("Indtast en enhed, fx cl eller stk (højst 20 tegn).");
        }

        if (request.StockQuantity is < 0 or > MaxQuantity || request.MinimumThreshold is < 0 or > MaxQuantity)
        {
            return ApiErrors.BadRequest("Beholdning og minimum skal være mellem 0 og 100.000.");
        }

        var ingredient = new Ingredient
        {
            Name = request.Name.Trim(),
            Unit = request.Unit.Trim(),
            StockQuantity = request.StockQuantity,
            MinimumThreshold = request.MinimumThreshold
        };

        return stockRepository.SaveIngredient(ingredient)
            ? Results.Created($"/api/stock/ingredients/{ingredient.Id}", ingredient.ToStockDto())
            : ApiErrors.Conflict("Der findes allerede en ingrediens med dette navn.");
    }

    private static IResult? ValidateQuantity(StockAdjustmentRequest request)
    {
        if (!Enum.IsDefined(request.Type))
        {
            return ApiErrors.BadRequest("Ukendt type af regulering.");
        }

        // A count may be 0 (nothing left on the shelf); deliveries and waste must be more than 0.
        var minimum = request.Type == StockAdjustmentType.Count ? 0 : 0.01m;
        if (request.Quantity < minimum || request.Quantity > MaxQuantity)
        {
            return ApiErrors.BadRequest(request.Type == StockAdjustmentType.Count
                ? "Den optalte mængde skal være 0 eller mere."
                : "Mængden skal være større end 0.");
        }

        return null;
    }
}
