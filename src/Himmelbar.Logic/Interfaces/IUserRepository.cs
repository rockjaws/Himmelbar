using Himmelbar.Logic.Models;
using Himmelbar.Shared.Enums;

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

    // ----------------------------------------------------------------------------------------
    // Added for the Should Have "Brugere og roller" - not yet in the class diagram.
    // ----------------------------------------------------------------------------------------

    /// <summary>Finds a staff member by phone number (staff login). Returns null if not found.</summary>
    Staff? GetStaffByPhone(string phoneNumber);

    /// <summary>Gets all staff, ordered by name.</summary>
    List<Staff> GetAllStaff();

    /// <summary>Saves a new staff member and sets the Id. Returns false if the phone number is already used by another staff member.</summary>
    bool SaveStaff(Staff staff);

    /// <summary>Changes the role of a staff member. Returns false if the staff member does not exist.</summary>
    bool UpdateStaffRole(int staffId, StaffRole role);

    /// <summary>
    /// Deletes a staff member. Orders they handled keep existing, but lose the link to them (staffId = NULL).
    /// Returns false if the staff member does not exist.
    /// </summary>
    bool DeleteStaff(int staffId);
}
