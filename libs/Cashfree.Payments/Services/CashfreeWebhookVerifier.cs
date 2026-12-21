using System.Security.Cryptography;
using System.Text;

namespace Cashfree.Payments.Services;

/// <summary>
/// Verifies Cashfree webhook signatures.
/// Signature = Base64(HMAC-SHA256(key: client secret, message: timestamp + rawBody)).
/// The raw body must be the exact bytes received; any re-serialisation breaks the check.
/// </summary>
public static class CashfreeWebhookVerifier
{
    public static string ComputeSignature(string timestamp, string rawBody, string secretKey)
    {
        var message = Encoding.UTF8.GetBytes(timestamp + rawBody);
        var key = Encoding.UTF8.GetBytes(secretKey);
        var hash = HMACSHA256.HashData(key, message);
        return Convert.ToBase64String(hash);
    }

    public static bool IsValid(string? timestamp, string rawBody, string? signature, string secretKey)
    {
        if (string.IsNullOrEmpty(timestamp) || string.IsNullOrEmpty(signature) || string.IsNullOrEmpty(secretKey))
        {
            return false;
        }

        var expected = Encoding.UTF8.GetBytes(ComputeSignature(timestamp, rawBody, secretKey));
        var actual = Encoding.UTF8.GetBytes(signature.Trim());

        // Constant-time comparison to avoid leaking the signature through timing.
        return expected.Length == actual.Length && CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
