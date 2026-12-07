using Himmelbar.Shared.Enums;

namespace Himmelbar.Logic.Models;

/// <summary>
/// A staff member in the bar (Staff in the class diagram).
/// Staff login and permissions belong to "Brugere og roller", which is Should Have.
/// </summary>
public class Staff
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public StaffRole Role { get; set; }

    /// <summary>The staff member moves an order to a new status (e.g. Ready when the drink is mixed).</summary>
    public void UpdateOrderStatus(Order order, OrderStatus newStatus)
    {
        ArgumentNullException.ThrowIfNull(order);
        order.UpdateStatus(newStatus);
    }

    /// <summary>
    /// Manually adjusts an ingredient: a positive amount is a delivery, a negative amount is shrinkage or waste.
    /// The change happens in memory. Persisting it belongs to "Manuel lagerregulering"
    /// (Should Have), which is not part of the MVP.
    /// </summary>
    /// <exception cref="InvalidOperationException">If the adjustment would make stock negative.</exception>
    public void AdjustStock(Ingredient ingredient, decimal amount)
    {
        ArgumentNullException.ThrowIfNull(ingredient);

        if (amount >= 0)
        {
            ingredient.AddStock(amount);
        }
        else if (!ingredient.DeductStock(-amount))
        {
            throw new InvalidOperationException($"Der er kun {ingredient.StockQuantity} {ingredient.Unit} {ingredient.Name} på lager.");
        }
    }
}
