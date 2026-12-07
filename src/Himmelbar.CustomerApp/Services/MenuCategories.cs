using Himmelbar.Shared.Enums;

namespace Himmelbar.CustomerApp.Services;

/// <summary>
/// The menu groups shown to the guest, as drawn in the wireframe "Ordrebestilling":
/// Cocktails, Mocktails, Snacks/Mad and Øvrige (beer and wine).
/// </summary>
public static class MenuCategories
{
    public sealed record MenuCategory(string Slug, string Title, string Description, IReadOnlyList<ProductCategory> Categories);

    public static readonly IReadOnlyList<MenuCategory> All =
    [
        new("cocktails", "Cocktails", "Klassikere og husets favoritter", [ProductCategory.Cocktail]),
        new("mocktails", "Mocktails", "Uden alkohol", [ProductCategory.Mocktail]),
        new("snacks", "Snacks/Mad", "Lidt at spise til drinksene", [ProductCategory.Snack]),
        new("oevrige", "Øvrige", "Øl og vin", [ProductCategory.Beer, ProductCategory.Wine])
    ];

    public static MenuCategory? FindBySlug(string? slug) =>
        All.FirstOrDefault(category => string.Equals(category.Slug, slug, StringComparison.OrdinalIgnoreCase));
}
