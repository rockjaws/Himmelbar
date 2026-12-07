using Himmelbar.Logic.Interfaces;

namespace Himmelbar.Api.Services;

/// <summary>
/// Simulated SMS sending: the message is written to the API log instead of being sent.
/// Sending real SMS requires a paid provider (e.g. GatewayAPI or Twilio), which is outside the
/// project's budget. A real provider can replace this class without other changes.
/// </summary>
public class ConsoleSmsSender(ILogger<ConsoleSmsSender> logger) : ISmsSender
{
    public void SendSms(string phoneNumber, string message)
    {
        logger.LogInformation("Simuleret SMS til {PhoneNumber}: {Message}", phoneNumber, message);
    }
}
