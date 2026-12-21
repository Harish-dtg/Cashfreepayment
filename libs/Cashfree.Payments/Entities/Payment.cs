namespace Cashfree.Payments.Entities;

public static class PaymentStatus
{
    public const string Pending = "Pending";
    public const string Paid = "Paid";
    public const string Failed = "Failed";
    public const string Expired = "Expired";
    public const string Terminated = "Terminated";
    public const string Unknown = "Unknown";
}

/// <summary>
/// Internal payment record. Card/UPI data and the payment session id are intentionally not stored.
/// </summary>
public class Payment
{
    public int Id { get; set; }

    /// <summary>Our order id, sent to Cashfree as order_id. Unique.</summary>
    public string OrderId { get; set; } = string.Empty;

    /// <summary>Cashfree's cf_order_id, filled after the create-order call succeeds.</summary>
    public string? CashfreeOrderId { get; set; }

    public string CustomerId { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;

    public string AddressLine1 { get; set; } = string.Empty;
    public string? AddressLine2 { get; set; }
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string Pincode { get; set; } = string.Empty;

    public decimal Amount { get; set; }
    public string Currency { get; set; } = "INR";

    public string PaymentStatus { get; set; } = Entities.PaymentStatus.Pending;

    /// <summary>"all" or "upi": which methods the hosted checkout offered for this order.</summary>
    public string PaymentMode { get; set; } = "all";

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? PaidAtUtc { get; set; }
}

/// <summary>Stores a hash of each processed webhook body so duplicate deliveries are ignored.</summary>
public class WebhookEvent
{
    public int Id { get; set; }

    /// <summary>SHA-256 hex of the raw webhook body.</summary>
    public string EventHash { get; set; } = string.Empty;

    public string EventType { get; set; } = string.Empty;
    public string? OrderId { get; set; }
    public DateTime ReceivedAtUtc { get; set; }
}
