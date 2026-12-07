using Himmelbar.Logic.Models;

namespace Himmelbar.Logic.Interfaces;

/// <summary>
/// Repository for guests and staff (IUserRepository in the class diagram).
/// Domain classes only know this interface, never the database itself (Repository pattern).
/// Realized by SqlDatabaseHandler in the API project.
/// </summary>
public interface IUserRepository
{
    /// <summary>Saves a new guest and sets the guest's Id. Returns false if the phone number already exists.</summary>
    bool SaveGuest(Guest guest);

    /// <summary>Finds a guest by phone number. Returns null if the number is not registered.</summary>
    Guest? GetGuestByPhone(string phoneNumber);

    /// <summary>
    /// Deletes the guest and all personal data (the guest's orders and order lines) in one transaction (GDPR).
    /// Returns false if the guest did not exist.
    /// </summary>
    bool DeleteGuestData(int guestId);

    /// <summary>Finds a staff member by id. Returns null if not found.</summary>
    Staff? GetStaffById(int staffId);
}
