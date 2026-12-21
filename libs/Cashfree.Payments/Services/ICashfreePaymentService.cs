using Cashfree.Payments.DTOs;

namespace Cashfree.Payments.Services;

public interface ICashfreePaymentService
{
    Task<CreatePaymentResponse> CreateOrderAsync(CreatePaymentRequest request, CancellationToken cancellationToken);

    /// <summary>Fetches the order from Cashfree, updates the local record and returns the verified status.</summary>
    Task<PaymentStatusResponse?> GetVerifiedStatusAsync(string orderId, CancellationToken cancellationToken);

    Task<WebhookResult> ProcessWebhookAsync(string rawBody, string? timestamp, string? signature, CancellationToken cancellationToken);
}

public enum WebhookOutcome
{
    InvalidSignature,
    Duplicate,
    Processed,
    Ignored,
}

public record WebhookResult(WebhookOutcome Outcome, string? Message = null);

/// <summary>Raised when Cashfree returns a non-success response. Message never contains secrets.</summary>
public class CashfreeApiException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
