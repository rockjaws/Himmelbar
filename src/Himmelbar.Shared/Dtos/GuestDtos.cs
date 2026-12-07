namespace Himmelbar.Shared.Dtos;

// DTOs (Data Transfer Objects) for the guest profile. DTOs are the objects sent as JSON between
// the API and the user interfaces, so the domain classes in Himmelbar.Logic are never exposed directly.

/// <summary>The part of the guest profile the user interface is allowed to see.</summary>
public record GuestDto(int Id, string Name, string PhoneNumber);

/// <summary>Request for a temporary login code sent to a mobile number (wireframe: "Send kode").</summary>
public record RequestLoginCodeRequest(string PhoneNumber);

/// <summary>
/// Response to a code request. Sending SMS is simulated in this version, so the code can be
/// returned here and shown on screen (controlled by the API setting LoginCode:ShowCodeOnScreen).
/// </summary>
public record LoginCodeResponse(string? SimulatedCode);

/// <summary>
/// Creates a guest profile (sequence diagram 1: createProfile(name, phoneNumber)).
/// IsOver18 is the guest's answer to the 18+ question, and Code is the temporary code from the SMS.
/// </summary>
public record CreateProfileRequest(string Name, string PhoneNumber, string Code, bool IsOver18);

/// <summary>Login for an existing guest using mobile number and temporary code.</summary>
public record LoginRequest(string PhoneNumber, string Code);

/// <summary>Response on profile creation/login: an access token and the guest's profile.</summary>
public record AuthResponse(string Token, GuestDto Guest);
