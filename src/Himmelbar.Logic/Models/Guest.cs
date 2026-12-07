using System.Text.RegularExpressions;
using Himmelbar.Logic.Interfaces;

namespace Himmelbar.Logic.Models;

/// <summary>
/// A guest with a personal profile (Guest in the class diagram).
/// The profile is identified by phone number, and the guest's orders are stored on the profile (core MVP item 2).
/// </summary>
public partial class Guest
{
    public const int MaxNameLength = 100; // VARCHAR(100) in the ER diagram

    private readonly IUserRepository _userRepository;

    // The class diagram only shows a "uses" dependency on IUserRepository, but the order history
    // (getOrderHistory) lives in IOrderRepository.getOrdersByGuest, so Guest uses that one too.
    private readonly IOrderRepository _orderRepository;

    public Guest(IUserRepository userRepository, IOrderRepository orderRepository)
    {
        _userRepository = userRepository;
        _orderRepository = orderRepository;
    }

    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>Phone number in the format +45XXXXXXXX.</summary>
    public string PhoneNumber { get; set; } = string.Empty;

    /// <summary>
    /// Has the guest confirmed being 18 or older? Not stored in the database (it is not in the
    /// ER diagram): a profile can only be created after a "yes", so every stored guest is verified.
    /// </summary>
    public bool IsAgeVerified { get; private set; }

    /// <summary>
    /// Creates the profile (sequence diagram 1, steps 1-10): first checks through
    /// IUserRepository.GetGuestByPhone that the number is not registered, then saves the guest with SaveGuest.
    /// Returns false if age is not verified, the data is invalid, or the number already exists.
    /// </summary>
    public bool CreateProfile(string name, string phoneNumber)
    {
        // The "No" branch of sequence diagram 1 is already blocked in the user interface.
        // This check makes sure the rule also holds if the API is called directly.
        if (!IsAgeVerified)
        {
            return false;
        }

        if (!IsValidName(name) || !IsValidPhoneNumber(phoneNumber))
        {
            return false;
        }

        // Steps 2-5: is the number already registered?
        if (_userRepository.GetGuestByPhone(phoneNumber) is not null)
        {
            return false;
        }

        Name = name.Trim();
        PhoneNumber = phoneNumber;

        // Steps 6-9: save the new guest.
        return _userRepository.SaveGuest(this);
    }

    /// <summary>Records the guest's answer to the 18+ question.</summary>
    public void VerifyAge(bool isOver18) => IsAgeVerified = isOver18;

    /// <summary>
    /// Deletes the profile and all related personal data, including the order history (GDPR, Must Have).
    /// </summary>
    public bool DeleteProfile() => _userRepository.DeleteGuestData(Id);

    /// <summary>Gets the guest's previous orders, newest first.</summary>
    public List<Order> GetOrderHistory() => _orderRepository.GetOrdersByGuest(Id);

    /// <summary>A valid name is not empty and at most 100 characters.</summary>
    public static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= MaxNameLength;

    /// <summary>A valid phone number is a Danish number: +45 followed by 8 digits.</summary>
    public static bool IsValidPhoneNumber(string? phoneNumber) =>
        phoneNumber is not null && DanishPhoneNumber().IsMatch(phoneNumber);

    [GeneratedRegex(@"^\+45\d{8}$")]
    private static partial Regex DanishPhoneNumber();
}
