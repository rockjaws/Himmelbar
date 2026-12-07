using System.Text.Json.Serialization;

namespace Himmelbar.Shared.Enums;

/// <summary>
/// The category of a product (enum ProductCategory in the class diagram).
/// ProductFactory uses the category to decide whether to create a Cocktail or a UnitItem.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ProductCategory>))]
public enum ProductCategory
{
    Cocktail = 0,
    Mocktail = 1,
    Beer = 2,
    Wine = 3,
    Snack = 4
}
