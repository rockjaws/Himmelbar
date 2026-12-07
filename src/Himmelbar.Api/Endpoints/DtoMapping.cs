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
            product.IsAvailable(1),
            ingredients);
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
