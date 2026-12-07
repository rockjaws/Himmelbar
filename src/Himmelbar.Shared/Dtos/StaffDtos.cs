using Himmelbar.Shared.Enums;

namespace Himmelbar.Shared.Dtos;

// DTOs for staff login and staff management (Should Have "Brugere og roller").

/// <summary>A staff member as shown in the staff app.</summary>
public record StaffDto(int Id, string Name, string PhoneNumber, StaffRole Role);

/// <summary>Response to a successful staff login: an access token and the staff member.</summary>
public record StaffAuthResponse(string Token, StaffDto Staff);

/// <summary>The owner creates a new staff member.</summary>
public record CreateStaffRequest(string Name, string PhoneNumber, StaffRole Role);

/// <summary>The owner changes the role of a staff member.</summary>
public record UpdateStaffRoleRequest(StaffRole Role);
