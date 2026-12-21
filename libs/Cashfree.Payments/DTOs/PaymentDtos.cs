using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cashfree.Payments.DTOs;

/// <summary>Which payment methods the hosted checkout offers for this order.</summary>
public static class PaymentModes
{
    /// <summary>All methods enabled for the merchant (UPI, cards, net banking, wallets, ...).</summary>
    public const string All = "all";

    /// <summary>UPI only: UPI intent and UPI QR. UPI collect (typing a VPA) is not offered.</summary>
    public const string Upi = "upi";

    /// <summary>Credit and debit cards only.</summary>
    public const string Card = "card";

    /// <summary>Net banking only.</summary>
    public const string NetBanking = "netbanking";
}

public class CreatePaymentRequest
{
    [Required, Range(typeof(decimal), "1", "1000000", ErrorMessage = "Amount must be between 1 and 1,000,000.")]
    public decimal Amount { get; set; }

    [Required, RegularExpression("^INR$", ErrorMessage = "Only INR is supported.")]
    public string Currency { get; set; } = "INR";

    [Required, StringLength(50, MinimumLength = 1)]
    [RegularExpression("^[A-Za-z0-9_-]+$", ErrorMessage = "CustomerId may contain letters, digits, '_' and '-' only.")]
    public string CustomerId { get; set; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 2)]
    public string CustomerName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(254)]
    public string CustomerEmail { get; set; } = string.Empty;

    [Required, RegularExpression("^[0-9]{10}$", ErrorMessage = "CustomerPhone must be 10 digits.")]
    public string CustomerPhone { get; set; } = string.Empty;

    /// <summary>Optional billing address. Stored with the payment for records only. Not sent to Cashfree.</summary>
    [StringLength(120)]
    public string? AddressLine1 { get; set; }

    [StringLength(120)]
    public string? AddressLine2 { get; set; }

    [StringLength(60)]
    public string? City { get; set; }

    [StringLength(60)]
    public string? State { get; set; }

    [RegularExpression("^$|^[1-9][0-9]{5}$", ErrorMessage = "Pincode must be 6 digits and cannot start with 0.")]
    public string? Pincode { get; set; }

    /// <summary>"upi" (default), "card", "netbanking" or "all".</summary>
    [RegularExpression("^(upi|card|netbanking|all)$", ErrorMessage = "PaymentMode must be upi, card, netbanking or all.")]
    public string PaymentMode { get; set; } = PaymentModes.Upi;
}

public class CreatePaymentResponse
{
    public string OrderId { get; set; } = string.Empty;
    public string PaymentSessionId { get; set; } = string.Empty;

    /// <summary>"Sandbox" or "Production", passed to the Cashfree JS SDK as its mode.</summary>
    public string Environment { get; set; } = string.Empty;
    public string OrderStatus { get; set; } = string.Empty;
    public string PaymentMode { get; set; } = PaymentModes.Upi;
}

public class PaymentStatusResponse
{
    public string OrderId { get; set; } = string.Empty;
    public string? CashfreeOrderId { get; set; }

    /// <summary>Pending, Paid, Failed, Expired, Terminated or Unknown.</summary>
    public string Status { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public DateTime? PaidAtUtc { get; set; }
}

// ---- Cashfree wire models (snake_case, matched with JsonPropertyName) ----

public class CashfreeCreateOrderRequest
{
    [JsonPropertyName("order_id")] public string OrderId { get; set; } = string.Empty;
    [JsonPropertyName("order_amount")] public decimal OrderAmount { get; set; }
    [JsonPropertyName("order_currency")] public string OrderCurrency { get; set; } = "INR";
    [JsonPropertyName("customer_details")] public CashfreeCustomerDetails CustomerDetails { get; set; } = new();
    [JsonPropertyName("order_meta")] public CashfreeOrderMeta OrderMeta { get; set; } = new();
}

public class CashfreeCustomerDetails
{
    [JsonPropertyName("customer_id")] public string CustomerId { get; set; } = string.Empty;
    [JsonPropertyName("customer_name")] public string CustomerName { get; set; } = string.Empty;
    [JsonPropertyName("customer_email")] public string CustomerEmail { get; set; } = string.Empty;
    [JsonPropertyName("customer_phone")] public string CustomerPhone { get; set; } = string.Empty;
}

public class CashfreeOrderMeta
{
    [JsonPropertyName("return_url")] public string ReturnUrl { get; set; } = string.Empty;

    /// <summary>Comma-separated Cashfree payment method codes, e.g. "upi". Omitted to allow all enabled methods.</summary>
    [JsonPropertyName("payment_methods")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PaymentMethods { get; set; }
}

public class CashfreeOrderResponse
{
    [JsonPropertyName("cf_order_id")] public JsonElement? CfOrderId { get; set; }
    [JsonPropertyName("order_id")] public string? OrderId { get; set; }
    [JsonPropertyName("order_amount")] public decimal? OrderAmount { get; set; }
    [JsonPropertyName("order_currency")] public string? OrderCurrency { get; set; }
    [JsonPropertyName("order_status")] public string? OrderStatus { get; set; }
    [JsonPropertyName("payment_session_id")] public string? PaymentSessionId { get; set; }
}

/// <summary>Webhook body. Read from the raw bytes after the signature check; never trust unverified bodies.</summary>
public class CashfreeWebhookRequest
{
    [JsonPropertyName("type")] public string? Type { get; set; }
    [JsonPropertyName("event_time")] public string? EventTime { get; set; }
    [JsonPropertyName("data")] public CashfreeWebhookData? Data { get; set; }
}

public class CashfreeWebhookData
{
    [JsonPropertyName("order")] public CashfreeWebhookOrder? Order { get; set; }
    [JsonPropertyName("payment")] public CashfreeWebhookPayment? Payment { get; set; }
}

public class CashfreeWebhookOrder
{
    [JsonPropertyName("order_id")] public string? OrderId { get; set; }
    [JsonPropertyName("order_amount")] public decimal? OrderAmount { get; set; }
    [JsonPropertyName("order_currency")] public string? OrderCurrency { get; set; }
}

public class CashfreeWebhookPayment
{
    [JsonPropertyName("cf_payment_id")] public JsonElement? CfPaymentId { get; set; }
    [JsonPropertyName("payment_status")] public string? PaymentStatus { get; set; }
    [JsonPropertyName("payment_amount")] public decimal? PaymentAmount { get; set; }
}
