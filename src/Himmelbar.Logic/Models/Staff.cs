using Himmelbar.Shared.Enums;
using Himmelbar.Shared.Security;

namespace Himmelbar.Logic.Models;

/// <summary>
/// A staff member in the bar (Staff in the class diagram).
/// Staff log in to the staff app with their mobile number and a temporary code, and their role
/// decides what they may do (Should Have "Brugere og roller").
/// </summary>
public class Staff
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>Mobile number in the format +45XXXXXXXX, used to log in. Added for "Brugere og roller".</summary>
    public string PhoneNumber { get; set; } = string.Empty;

    public StaffRole Role { get; set; }

    // ----- Permissions per role. The rules themselves are in Shared/Security/StaffPermissions, -----
    // ----- so the staff app hides exactly what the API refuses.                                  -----

    /// <summary>May see the order overview and move orders forward (every role).</summary>
    public bool CanHandleOrders() => StaffPermissions.CanHandleOrders(Role);

    /// <summary>May register deliveries, waste and stock counts (every role).</summary>
    public bool CanAdjustStock() => StaffPermissions.CanAdjustStock(Role);

    /// <summary>May change the menu and prices (owner only).</summary>
    public bool CanManageMenu() => StaffPermissions.CanManageMenu(Role);

    /// <summary>May create staff and assign roles (owner only).</summary>
    public bool CanManageStaff() => StaffPermissions.CanManageStaff(Role);

    /// <summary>
    /// The staff member moves an order to a new status (e.g. Ready when the drink is mixed) and
    /// becomes the one handling the order (association "handles" 0..1 → 0..*).
    /// </summary>
    public void UpdateOrderStatus(Order order, OrderStatus newStatus)
    {
        ArgumentNullException.ThrowIfNull(order);

        var previousStaffId = order.StaffId;
        order.StaffId = Id;
        try
        {
            order.UpdateStatus(newStatus);
        }
        catch
        {
            // The status change was rejected, so this staff member did not take over the order.
            order.StaffId = previousStaffId;
            throw;
        }
    }

    /// <summary>
    /// Manually adjusts an ingredient in memory: a positive amount is a delivery, a negative amount
    /// is shrinkage or waste. Used to validate an adjustment before it is saved through
    /// IStockRepository.AdjustIngredientStock.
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

    /// <summary>A valid staff name is not empty and at most 100 characters.</summary>
    public static bool IsValidName(string? name) => Guest.IsValidName(name);
}
