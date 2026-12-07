namespace Himmelbar.Logic.Interfaces;

/// <summary>
/// Sends SMS messages with temporary login codes (wireframe: "Send kode" / "Indtast kode").
/// Sending is simulated in this version (ConsoleSmsSender in the API writes the message to the log),
/// but a real SMS provider can be plugged in behind this interface without changing the rest of the system.
/// Not part of the class diagram.
/// </summary>
public interface ISmsSender
{
    void SendSms(string phoneNumber, string message);
}
