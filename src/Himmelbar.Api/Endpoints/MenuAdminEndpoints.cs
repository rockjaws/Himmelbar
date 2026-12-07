using Himmelbar.Api.Services;
using Himmelbar.Logic.Interfaces;
using Himmelbar.Logic.Models;
using Himmelbar.Logic.Services;
using Himmelbar.Shared.Dtos;

namespace Himmelbar.Api.Endpoints;

/// <summary>
/// The owner's menu administration (Should Have "Menukort og priser"): create, edit and hide products
/// with name, description, price, category and recipe - without help from a developer.
/// Only staff with permission (Staff.CanManageMenu = the owner) may use these endpoints.
/// </summary>
public static class MenuAdminEndpoints
{
    private const int MaxNameLength = 100;          // VARCHAR(100) in the ER diagram
    private const int MaxDescriptionLength = 500;   // VARCHAR(500)
    private const int MaxGlassTypeLength = 50;      // VARCHAR(50)
    private const int MaxInstructionsLength = 1000; // VARCHAR(1000)
    private const decimal MaxPrice = 10_000;

    public static void MapMenuAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var menu = app.MapGroup("/api/menu").WithTags("Menukort (ejer)").RequireStaffKey().RequireStaff(staff => staff.CanManageMenu());
        menu.MapGet("/products", GetProducts);
        menu.MapPost("/products", CreateProduct);
        menu.MapPut("/products/{productId:int}", UpdateProduct);
        menu.MapPut("/products/{productId:int}/active", SetActive);
    }

    /// <summary>Every product, including hidden ones.</summary>
    private static IResult GetProducts(IProductRepository productRepository) =>
        Results.Ok(productRepository.GetAllProducts().Select(product => product.ToAdminDto()).ToList());

    private static IResult CreateProduct(SaveProductRequest request, IProductRepository productRepository, IStockRepository stockRepository)
    {
        if (Validate(request) is { } error)
        {
            return ApiErrors.BadRequest(error);
        }

        // Factory pattern: the category decides whether a Cocktail or a UnitItem is created.
        var product = new ProductFactory().CreateProduct(request.Category, request.Name, request.Description, request.Price, request.ContainsAlcohol);
        product.IsActive = request.IsActive;

        Recipe? recipe = null;
        if (product is Cocktail cocktail)
        {
            if (BuildRecipe(request, stockRepository, out recipe) is { } recipeError)
            {
                return ApiErrors.BadRequest(recipeError);
            }

            ApplyCocktailDetails(cocktail, request);
        }
        else if (product is UnitItem unitItem)
        {
            unitItem.StockQuantity = request.StartingStock ?? 0;
            unitItem.MinimumThreshold = request.MinimumThreshold ?? 0;
        }

        productRepository.SaveProduct(product);

        if (recipe is not null)
        {
            recipe.CocktailId = product.Id;
            productRepository.SaveRecipe(recipe);
            ((Cocktail)product).Recipe = recipe;
        }

        return Results.Created($"/api/menu/products/{product.Id}", product.ToAdminDto());
    }

    private static IResult UpdateProduct(int productId, SaveProductRequest request, IProductRepository productRepository, IStockRepository stockRepository)
    {
        if (Validate(request) is { } error)
        {
            return ApiErrors.BadRequest(error);
        }

        var product = productRepository.GetAllProducts().FirstOrDefault(product => product.Id == productId);
        if (product is null)
        {
            return ApiErrors.NotFound("Produktet findes ikke.");
        }

        // A cocktail (with recipe) and a unit item (with own stock) are stored differently, so the
        // category can only change within the same kind (e.g. Cocktail → Mocktail, Beer → Wine).
        var wantedKind = new ProductFactory().CreateProduct(request.Category, request.Name, request.Description, request.Price, request.ContainsAlcohol);
        if (wantedKind.GetType() != product.GetType())
        {
            return ApiErrors.BadRequest("En cocktail kan ikke laves om til en stykvare eller omvendt. Opret et nyt produkt og skjul det gamle.");
        }

        product.Name = request.Name.Trim();
        product.Description = request.Description?.Trim() ?? string.Empty;
        product.Price = request.Price;
        product.Category = request.Category;
        product.ContainsAlcohol = request.ContainsAlcohol;
        product.IsActive = request.IsActive;

        Recipe? recipe = null;
        switch (product)
        {
            case Cocktail cocktail:
                if (BuildRecipe(request, stockRepository, out recipe) is { } recipeError)
                {
                    return ApiErrors.BadRequest(recipeError);
                }

                ApplyCocktailDetails(cocktail, request);
                break;
            case UnitItem unitItem:
                unitItem.MinimumThreshold = request.MinimumThreshold ?? unitItem.MinimumThreshold;
                break;
        }

        if (!productRepository.UpdateProduct(product))
        {
            return ApiErrors.Conflict("Produktet kunne ikke gemmes. Opdater siden og prøv igen.");
        }

        if (recipe is not null)
        {
            recipe.CocktailId = product.Id;
            productRepository.UpdateRecipe(recipe);
            ((Cocktail)product).Recipe = recipe;
        }

        return Results.Ok(product.ToAdminDto());
    }

    /// <summary>Shows or hides a product on the guests' menu.</summary>
    private static IResult SetActive(int productId, SetProductActiveRequest request, IProductRepository productRepository)
    {
        var product = productRepository.GetAllProducts().FirstOrDefault(product => product.Id == productId);
        if (product is null)
        {
            return ApiErrors.NotFound("Produktet findes ikke.");
        }

        product.IsActive = request.IsActive;
        return productRepository.UpdateProduct(product)
            ? Results.Ok(product.ToAdminDto())
            : ApiErrors.Conflict("Produktet kunne ikke gemmes. Opdater siden og prøv igen.");
    }

    /// <summary>Checks the fields shared by all products. Returns a Danish error message or null.</summary>
    private static string? Validate(SaveProductRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > MaxNameLength)
        {
            return $"Indtast et navn (højst {MaxNameLength} tegn).";
        }

        if ((request.Description?.Trim().Length ?? 0) > MaxDescriptionLength)
        {
            return $"Beskrivelsen må højst være {MaxDescriptionLength} tegn.";
        }

        if (request.Price is < 0 or > MaxPrice)
        {
            return "Prisen skal være mellem 0 og 10.000 kr.";
        }

        if (!Enum.IsDefined(request.Category))
        {
            return "Vælg en kategori.";
        }

        if ((request.GlassType?.Trim().Length ?? 0) > MaxGlassTypeLength)
        {
            return $"Glastypen må højst være {MaxGlassTypeLength} tegn.";
        }

        if ((request.Instructions?.Trim().Length ?? 0) > MaxInstructionsLength)
        {
            return $"Fremgangsmåden må højst være {MaxInstructionsLength} tegn.";
        }

        if (request.PreparationTimeMinutes is < 0 or > 120)
        {
            return "Tilberedningstiden skal være mellem 0 og 120 minutter.";
        }

        if (request.StartingStock is < 0 || request.MinimumThreshold is < 0)
        {
            return "Lager og minimum kan ikke være negative.";
        }

        return null;
    }

    /// <summary>
    /// Builds the recipe from the request. A cocktail needs at least one ingredient, otherwise the
    /// system cannot deduct stock when it is sold (core MVP item 3).
    /// </summary>
    private static string? BuildRecipe(SaveProductRequest request, IStockRepository stockRepository, out Recipe? recipe)
    {
        recipe = null;
        if (request.RecipeLines is null || request.RecipeLines.Count == 0)
        {
            return "En cocktail skal have mindst én ingrediens i opskriften.";
        }

        if (request.RecipeLines.Select(line => line.IngredientId).Distinct().Count() != request.RecipeLines.Count)
        {
            return "Den samme ingrediens må kun stå én gang i opskriften.";
        }

        var ingredients = stockRepository.GetAllIngredients().ToDictionary(ingredient => ingredient.Id);
        var result = new Recipe { Instructions = request.Instructions?.Trim() ?? string.Empty };

        foreach (var line in request.RecipeLines)
        {
            if (!ingredients.TryGetValue(line.IngredientId, out var ingredient))
            {
                return "En af ingredienserne findes ikke. Opdater siden og prøv igen.";
            }

            if (line.Amount is <= 0 or > 1000)
            {
                return $"Mængden af {ingredient.Name} skal være større end 0.";
            }

            // The recipe line uses the ingredient's own unit, so stock and consumption always match.
            result.RecipeLines.Add(new RecipeLine { Ingredient = ingredient, Amount = line.Amount, Unit = ingredient.Unit });
        }

        recipe = result;
        return null;
    }

    private static void ApplyCocktailDetails(Cocktail cocktail, SaveProductRequest request)
    {
        cocktail.GlassType = request.GlassType?.Trim() ?? string.Empty;
        cocktail.PreparationTimeMinutes = request.PreparationTimeMinutes ?? 0;
    }
}
