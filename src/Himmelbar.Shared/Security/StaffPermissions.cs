using Himmelbar.Shared.Enums;

namespace Himmelbar.Shared.Security;

/// <summary>
/// What each staff role may do (Should Have "Brugere og roller": "tildele medarbejdere forskellige roller
/// og rettigheder ... så alle kun ser relevante oplysninger og kan ikke ændre priser").
/// Lives in Shared so the API (which enforces the rules through Staff) and the staff app (which hides
/// what the role cannot use) always agree.
/// </summary>
public static class StaffPermissions
{
    /// <summary>Every role may see the order overview and move orders forward.</summary>
    public static bool CanHandleOrders(StaffRole role) => true;

    /// <summary>Every role may register deliveries, waste and stock counts.</summary>
    public static bool CanAdjustStock(StaffRole role) => true;

    /// <summary>Only the owner may change the menu and prices.</summary>
    public static bool CanManageMenu(StaffRole role) => role == StaffRole.Owner;

    /// <summary>Only the owner may create staff and assign roles.</summary>
    public static bool CanManageStaff(StaffRole role) => role == StaffRole.Owner;
}
