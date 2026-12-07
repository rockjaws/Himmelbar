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
}
