using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Himmelbar.Logic.Interfaces;

namespace Himmelbar.Logic.Services;

/// <summary>
/// Issues and verifies temporary login codes for a guest's mobile number
/// (wireframe: "Opret bruger med mobil nr." → "Send kode" → "Indtast kode").
/// Codes are only kept in memory and are therefore not part of the database / ER diagram.
/// </summary>
public class LoginCodeService
{
    public const int CodeLength = 5;                                  // "XXXXX" in the wireframe
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);
    public const int MaxAttempts = 5;                                 // protects against guessing the code

    private readonly ISmsSender _smsSender;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, PendingCode> _pendingCodes = new();

    public LoginCodeService(ISmsSender smsSender, TimeProvider timeProvider)
    {
        _smsSender = smsSender;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// Creates a new random code for the number, sends it by SMS and returns it.
    /// Any previous code for the same number becomes invalid.
    /// </summary>
    public string SendCode(string phoneNumber)
    {
        var code = RandomNumberGenerator.GetInt32(0, (int)Math.Pow(10, CodeLength)).ToString($"D{CodeLength}");
        var expiresAt = _timeProvider.GetUtcNow() + CodeLifetime;

        _pendingCodes[phoneNumber] = new PendingCode(code, expiresAt);
        _smsSender.SendSms(phoneNumber, $"Din kode til Himmelbar er {code}. Koden udløber om {CodeLifetime.TotalMinutes:0} minutter.");
        return code;
    }

    /// <summary>
    /// Verifies the code. A correct code can only be used once. After too many wrong attempts,
    /// or when the code has expired, the guest must request a new code.
    /// </summary>
    public bool VerifyCode(string phoneNumber, string code)
    {
        if (!_pendingCodes.TryGetValue(phoneNumber, out var pending))
        {
            return false;
        }

        if (_timeProvider.GetUtcNow() > pending.ExpiresAt || pending.Attempts >= MaxAttempts)
        {
            _pendingCodes.TryRemove(phoneNumber, out _);
            return false;
        }

        // Constant-time comparison, so the response time does not reveal how many digits were right.
        var isMatch = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(pending.Code),
            Encoding.UTF8.GetBytes(code?.Trim() ?? string.Empty));

        if (isMatch)
        {
            _pendingCodes.TryRemove(phoneNumber, out _);
            return true;
        }

        pending.RegisterFailedAttempt();
        return false;
    }

    private sealed class PendingCode(string code, DateTimeOffset expiresAt)
    {
        private int _attempts;

        public string Code { get; } = code;
        public DateTimeOffset ExpiresAt { get; } = expiresAt;
        public int Attempts => _attempts;

        // Interlocked, because several requests can hit the same code at the same time.
        public void RegisterFailedAttempt() => Interlocked.Increment(ref _attempts);
    }
}
