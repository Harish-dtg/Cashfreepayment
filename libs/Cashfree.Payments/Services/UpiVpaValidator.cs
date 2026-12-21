using System.Text.RegularExpressions;

namespace Cashfree.Payments.Services;

public sealed record UpiValidationResult(bool IsValidFormat, string? Handle, string? Error)
{
    public static UpiValidationResult Valid(string handle) => new(true, handle, null);
    public static UpiValidationResult Invalid(string error) => new(false, null, error);
}

/// <summary>
/// Format-only validation of a UPI ID (VPA), e.g. name@bank.
/// This does NOT check that the account exists, belongs to the person, or can receive money.
/// A valid format is never treated as payment confirmation.
/// </summary>
public static class UpiVpaValidator
{
    // Local part: letters, digits, '.', '-', '_' (2 to 256 chars).
    // Handle: PSP/bank handle, letters only (2 to 64 chars), e.g. ybl, oksbi, paytm, axl.
    private static readonly Regex VpaPattern = new(
        "^[A-Za-z0-9._-]{2,256}@[A-Za-z]{2,64}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static UpiValidationResult Validate(string? vpa)
    {
        var value = vpa?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return UpiValidationResult.Invalid("Enter a UPI ID.");
        }

        if (!VpaPattern.IsMatch(value))
        {
            return UpiValidationResult.Invalid("Enter a valid UPI ID in the form name@bank.");
        }

        var handle = value[(value.IndexOf('@') + 1)..].ToLowerInvariant();
        return UpiValidationResult.Valid(handle);
    }

    public static bool IsValidFormat(string? vpa) => Validate(vpa).IsValidFormat;
}
