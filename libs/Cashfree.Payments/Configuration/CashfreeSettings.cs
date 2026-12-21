namespace Cashfree.Payments.Configuration;

/// <summary>
/// Cashfree PG settings. Secrets (AppId, SecretKey) must come from environment variables,
/// user-secrets or the secret store, never from source-controlled appsettings files.
/// </summary>
public class CashfreeSettings
{
    public const string SectionName = "Cashfree";

    public const string SandboxEnvironment = "Sandbox";
    public const string ProductionEnvironment = "Production";

    /// <summary>Cashfree x-client-id.</summary>
    public string AppId { get; set; } = string.Empty;

    /// <summary>Cashfree x-client-secret. Used for API auth and webhook HMAC signing.</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>"Sandbox" or "Production". Selects the API host and the JS SDK mode.</summary>
    public string Environment { get; set; } = SandboxEnvironment;

    /// <summary>x-api-version header value, format YYYY-MM-DD.</summary>
    public string ApiVersion { get; set; } = "2026-01-01";

    /// <summary>
    /// Browser return URL after checkout. Cashfree replaces "{order_id}" with the order id.
    /// Example: http://localhost:5173/payment/return?order_id={order_id}
    /// </summary>
    public string ReturnUrl { get; set; } = string.Empty;

    public string BaseUrl => Environment == ProductionEnvironment
        ? "https://api.cashfree.com/pg/"
        : "https://sandbox.cashfree.com/pg/";

    public static bool IsValidEnvironment(string? value) =>
        value == SandboxEnvironment || value == ProductionEnvironment;
}
