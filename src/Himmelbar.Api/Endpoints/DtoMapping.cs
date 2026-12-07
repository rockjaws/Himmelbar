using Himmelbar.Logic.Models;
using Himmelbar.Shared.Dtos;

namespace Himmelbar.Api.Endpoints;

/// <summary>
/// Converts domain objects to DTOs before they are sent as JSON. This keeps the domain classes
/// (with their repository dependencies) inside the API, and controls exactly which data leaves the server.
/// </summary>
public static class DtoMapping
{
    public static GuestDto ToDto(this Guest guest) => new(guest.Id, guest.Name, guest.PhoneNumber);

    public static TableDto ToDto(this Table table) =>
        new(table.Id, table.TableNumber, table.Area, table.SeatCount, table.IsOpen, table.QrCode);

    public static ProductDto ToDto(this Product product)
    {
        // For cocktails the guest can see the ingredients on the product card (wireframe "Ordrebestilling").
        var ingredients = product is Cocktail { Recipe: not null } cocktail
            ? cocktail.Recipe.RecipeLines.Select(line => line.Ingredient.Name).Distinct().ToList()
            : new List<string>();

        return new ProductDto(
            product.Id,
            product.Name,
            product.Description,
            product.Price,
            product.Category,
            product.ContainsAlcohol,
            product.IsActive && product.IsAvailable(1),
            ingredients);
    }

    public static StaffDto ToDto(this Staff staff) => new(staff.Id, staff.Name, staff.PhoneNumber, staff.Role);

    public static IngredientStockDto ToStockDto(this Ingredient ingredient) =>
        new(ingredient.Id, ingredient.Name, ingredient.StockQuantity, ingredient.Unit, ingredient.MinimumThreshold, ingredient.IsBelowMinimum);

    public static UnitItemStockDto ToStockDto(this UnitItem unitItem) =>
        new(unitItem.Id, unitItem.Name, unitItem.Category, unitItem.StockQuantity, unitItem.MinimumThreshold, unitItem.IsActive, unitItem.IsBelowMinimum);

    /// <summary>Every editable detail of a product, for the owner's menu administration.</summary>
    public static AdminProductDto ToAdminDto(this Product product)
    {
        var cocktail = product as Cocktail;
        var unitItem = product as UnitItem;
        var recipeLines = cocktail?.Recipe?.RecipeLines
            .Select(line => new RecipeLineDto(line.Ingredient.Id, line.Ingredient.Name, line.Amount, line.Unit))
            .ToList() ?? new List<RecipeLineDto>();

        return new AdminProductDto(
            product.Id,
            product.Name,
            product.Description,
            product.Price,
            product.Category,
            product.ContainsAlcohol,
            product.IsActive,
            cocktail?.GlassType,
            cocktail?.PreparationTimeMinutes,
            cocktail?.Recipe?.Instructions,
            recipeLines,
            unitItem?.StockQuantity,
            unitItem?.MinimumThreshold);
    }

    public static OrderDto ToDto(this Order order)
    {
        var table = order.Table ?? throw new InvalidOperationException("Ordren mangler et bord.");

        var lines = order.OrderLines
            .Select(line => new OrderLineDto(
                line.Product.Id,
                line.Product.Name,
                line.Product.Category,
                line.Quantity,
                line.CalculateLinePrice(),
                line.Customization,
                line.BarNote))
            .ToList();

        return new OrderDto(
            order.Id,
            order.OrderNumber,
            order.CreatedAt,
            order.Status,
            order.IsIdCheckRequired,
            table.TableNumber,
            table.Area,
            lines,
            order.CalculateTotalPrice());
    }
}
