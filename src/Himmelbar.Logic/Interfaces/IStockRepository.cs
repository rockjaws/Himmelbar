using Himmelbar.Logic.Models;

namespace Himmelbar.Logic.Interfaces;

/// <summary>
/// Repository for stock levels (IStockRepository in the class diagram).
/// Realized by SqlDatabaseHandler in the API project.
/// </summary>
public interface IStockRepository
{
    /// <summary>Gets an ingredient. Returns null if it does not exist.</summary>
    Ingredient? GetIngredientById(int ingredientId);

    /// <summary>
    /// Deducts the consumption of all order lines from stock in one database transaction
    /// (sequence diagram 2, steps 7-10). Cocktails are deducted per ingredient through their recipe,
    /// unit items are deducted per piece. If there is not enough of even one item, the whole
    /// transaction is rolled back and the method returns false - so stock can never go negative.
    /// </summary>
    bool UpdateStockTransaction(IReadOnlyList<OrderLine> orderLines);

    /// <summary>Sets the stock level of a unit item (e.g. after a stock count). Returns false for invalid values.</summary>
    bool UpdateUnitItemStock(int productId, int quantity);

    /// <summary>Checks whether there is enough stock to make/sell the requested quantity of a product.</summary>
    bool CheckStockAvailability(int productId, int quantity);

    // ----------------------------------------------------------------------------------------
    // Added for the Should Haves "Manuel lagerregulering" and "Menukort og priser" -
    // not yet in the class diagram.
    // ----------------------------------------------------------------------------------------

    /// <summary>Gets all ingredients, ordered by name.</summary>
    List<Ingredient> GetAllIngredients();

    /// <summary>Saves a new ingredient and sets its Id. Returns false if an ingredient with the same name exists.</summary>
    bool SaveIngredient(Ingredient ingredient);

    /// <summary>
    /// Adds <paramref name="amount"/> to an ingredient's stock (negative = shrinkage/waste) in one atomic
    /// update, so it cannot clash with orders deducting stock at the same time. Returns false if the
    /// ingredient does not exist or the stock would become negative.
    /// </summary>
    bool AdjustIngredientStock(int ingredientId, decimal amount);

    /// <summary>Sets an ingredient's stock to a counted quantity. Returns false for negative values or an unknown ingredient.</summary>
    bool UpdateIngredientStock(int ingredientId, decimal quantity);

    /// <summary>
    /// Adds <paramref name="amount"/> to a unit item's stock (negative = shrinkage/waste) in one atomic update.
    /// Returns false if the product is not a unit item or the stock would become negative.
    /// </summary>
    bool AdjustUnitItemStock(int productId, int amount);
}
