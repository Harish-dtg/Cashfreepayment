using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cashfree.Payments.Configuration;
using Cashfree.Payments.Data;
using Cashfree.Payments.DTOs;
using Cashfree.Payments.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Cashfree.Payments.Services;

public class CashfreePaymentService(
    IHttpClientFactory httpClientFactory,
    PaymentsDbContext db,
    IOptions<CashfreeSettings> options,
    ILogger<CashfreePaymentService> logger) : ICashfreePaymentService
{
    public const string HttpClientName = "cashfree";

    // Cashfree payment method codes for each of our modes. "cc"/"dc" are credit/debit cards, "nb" is net banking.
    private const string CashfreeUpiMethodCode = "upi";
    private const string CashfreeCardMethodCodes = "cc,dc";
    private const string CashfreeNetBankingMethodCode = "nb";

    /// <summary>
    /// Maps our payment mode to Cashfree payment method codes. Returns null for "all" and for unknown modes.
    /// </summary>
    public static string? CashfreeMethodsFor(string paymentMode) => paymentMode switch
    {
        PaymentModes.Upi => CashfreeUpiMethodCode,
        PaymentModes.Card => CashfreeCardMethodCodes,
        PaymentModes.NetBanking => CashfreeNetBankingMethodCode,
        _ => null,
    };

    // Webhook types from Cashfree. PAYMENT_SUCCESS_WEBHOOK is documented as the final confirmation of a payment.
    // PAYMENT_FAILED_WEBHOOK is assumed from Cashfree's naming; verify it against the webhook docs before go-live.
    private const string PaymentSuccessWebhook = "PAYMENT_SUCCESS_WEBHOOK";
    private const string PaymentFailedWebhook = "PAYMENT_FAILED_WEBHOOK";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private CashfreeSettings Settings => options.Value;

    public async Task<CreatePaymentResponse> CreateOrderAsync(CreatePaymentRequest request, CancellationToken cancellationToken)
    {
        if (decimal.Round(request.Amount, 2) != request.Amount)
        {
            throw new ArgumentException("Amount can have at most two decimal places.");
        }

        var paymentMode = string.IsNullOrWhiteSpace(request.PaymentMode) ? PaymentModes.Upi : request.PaymentMode;
        var paymentMethods = CashfreeMethodsFor(paymentMode)
            ?? (paymentMode == PaymentModes.All
                ? null
                : throw new ArgumentException("PaymentMode must be upi, card, netbanking or all."));

        var now = DateTime.UtcNow;
        var orderId = "ORD_" + Guid.NewGuid().ToString("N");

        var payment = new Payment
        {
            OrderId = orderId,
            CustomerId = request.CustomerId,
            CustomerName = request.CustomerName,
            CustomerEmail = request.CustomerEmail,
            CustomerPhone = request.CustomerPhone,
            AddressLine1 = request.AddressLine1?.Trim() ?? string.Empty,
            AddressLine2 = request.AddressLine2?.Trim(),
            City = request.City?.Trim() ?? string.Empty,
            State = request.State?.Trim() ?? string.Empty,
            Pincode = request.Pincode ?? string.Empty,
            Amount = request.Amount,
            Currency = "INR",
            PaymentStatus = Entities.PaymentStatus.Pending,
            PaymentMode = paymentMode,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };

        db.Payments.Add(payment);
        await db.SaveChangesAsync(cancellationToken);

        var body = new CashfreeCreateOrderRequest
        {
            OrderId = orderId,
            OrderAmount = request.Amount,
            OrderCurrency = "INR",
            CustomerDetails = new CashfreeCustomerDetails
            {
                CustomerId = request.CustomerId,
                CustomerName = request.CustomerName,
                CustomerEmail = request.CustomerEmail,
                CustomerPhone = request.CustomerPhone,
            },
            OrderMeta = new CashfreeOrderMeta
            {
                ReturnUrl = Settings.ReturnUrl,
                // Restricts the hosted checkout to the chosen methods. "all" leaves the merchant's enabled methods in place.
                PaymentMethods = paymentMethods,
            },
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "orders")
        {
            Content = JsonContent.Create(body),
        };
        AddCashfreeHeaders(httpRequest);

        var client = httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.SendAsync(httpRequest, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            payment.PaymentStatus = Entities.PaymentStatus.Failed;
            payment.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);

            logger.LogWarning(
                "Cashfree create-order failed with HTTP {StatusCode} for internal order {OrderId}",
                (int)response.StatusCode, orderId);

            throw new CashfreeApiException((int)response.StatusCode, DescribeGatewayFailure(response.StatusCode));
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        var order = JsonSerializer.Deserialize<CashfreeOrderResponse>(json, JsonOptions)
            ?? throw new CashfreeApiException(502, "Payment gateway returned an empty response.");

        if (string.IsNullOrWhiteSpace(order.PaymentSessionId))
        {
            throw new CashfreeApiException(502, "Payment gateway did not return a payment session.");
        }

        payment.CashfreeOrderId = order.CfOrderId?.ToString();
        payment.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Created Cashfree order for internal order {OrderId} (mode {PaymentMode})", orderId, paymentMode);

        return new CreatePaymentResponse
        {
            OrderId = orderId,
            PaymentSessionId = order.PaymentSessionId,
            Environment = Settings.Environment,
            OrderStatus = order.OrderStatus ?? "ACTIVE",
            PaymentMode = paymentMode,
        };
    }

    public async Task<PaymentStatusResponse?> GetVerifiedStatusAsync(string orderId, CancellationToken cancellationToken)
    {
        var payment = await db.Payments.FirstOrDefaultAsync(p => p.OrderId == orderId, cancellationToken);
        if (payment is null)
        {
            return null;
        }

        // Once confirmed by a verified webhook or status call, never downgrade the status.
        if (payment.PaymentStatus == Entities.PaymentStatus.Paid)
        {
            return ToResponse(payment);
        }

        using var httpRequest = new HttpRequestMessage(HttpMethod.Get, $"orders/{Uri.EscapeDataString(orderId)}");
        AddCashfreeHeaders(httpRequest);

        var client = httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.SendAsync(httpRequest, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Cashfree order lookup failed with HTTP {StatusCode}", (int)response.StatusCode);
            throw new CashfreeApiException((int)response.StatusCode, DescribeGatewayFailure(response.StatusCode));
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        var order = JsonSerializer.Deserialize<CashfreeOrderResponse>(json, JsonOptions)
            ?? throw new CashfreeApiException(502, "Payment gateway returned an empty response.");

        if (!string.Equals(order.OrderId, orderId, StringComparison.Ordinal))
        {
            throw new CashfreeApiException(502, "Payment gateway returned a different order id.");
        }

        var status = MapOrderStatus(order.OrderStatus);

        // Never mark an order as paid if the amount Cashfree reports differs from ours.
        if (status == Entities.PaymentStatus.Paid &&
            (order.OrderAmount is null || decimal.Round(order.OrderAmount.Value, 2) != payment.Amount))
        {
            logger.LogWarning("Amount mismatch on status check for internal order {OrderId}", orderId);
            status = Entities.PaymentStatus.Unknown;
        }

        payment.PaymentStatus = status;
        payment.CashfreeOrderId ??= order.CfOrderId?.ToString();
        payment.UpdatedAtUtc = DateTime.UtcNow;
        if (status == Entities.PaymentStatus.Paid)
        {
            payment.PaidAtUtc ??= DateTime.UtcNow;
        }

        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(payment);
    }

    public async Task<WebhookResult> ProcessWebhookAsync(
        string rawBody,
        string? timestamp,
        string? signature,
        CancellationToken cancellationToken)
    {
        if (!CashfreeWebhookVerifier.IsValid(timestamp, rawBody, signature, Settings.SecretKey))
        {
            logger.LogWarning("Rejected Cashfree webhook with invalid signature");
            return new WebhookResult(WebhookOutcome.InvalidSignature);
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawBody))).ToLowerInvariant();
        if (await db.WebhookEvents.AnyAsync(e => e.EventHash == hash, cancellationToken))
        {
            return new WebhookResult(WebhookOutcome.Duplicate);
        }

        CashfreeWebhookRequest? webhook;
        try
        {
            webhook = JsonSerializer.Deserialize<CashfreeWebhookRequest>(rawBody, JsonOptions);
        }
        catch (JsonException)
        {
            webhook = null;
        }

        var eventType = Truncate(webhook?.Type ?? "UNKNOWN", 100);
        var orderId = webhook?.Data?.Order?.OrderId;
        if (orderId is not null && orderId.Length > 45)
        {
            orderId = null;
        }

        var outcome = WebhookOutcome.Ignored;
        var message = "No action required.";

        var payment = orderId is null
            ? null
            : await db.Payments.FirstOrDefaultAsync(p => p.OrderId == orderId, cancellationToken);

        if (payment is not null)
        {
            var now = DateTime.UtcNow;
            var reportedAmount = webhook?.Data?.Order?.OrderAmount;
            var amountMatches = reportedAmount is not null && decimal.Round(reportedAmount.Value, 2) == payment.Amount;

            if (webhook?.Type == PaymentSuccessWebhook
                && webhook.Data?.Payment?.PaymentStatus == "SUCCESS"
                && payment.PaymentStatus != Entities.PaymentStatus.Paid)
            {
                if (amountMatches)
                {
                    payment.PaymentStatus = Entities.PaymentStatus.Paid;
                    payment.PaidAtUtc = now;
                    payment.UpdatedAtUtc = now;
                    outcome = WebhookOutcome.Processed;
                    message = "Payment marked as paid.";
                }
                else
                {
                    logger.LogWarning("Amount mismatch on success webhook for internal order {OrderId}", payment.OrderId);
                    message = "Amount mismatch; payment not marked as paid.";
                }
            }
            else if (webhook?.Type == PaymentFailedWebhook && payment.PaymentStatus == Entities.PaymentStatus.Pending)
            {
                payment.PaymentStatus = Entities.PaymentStatus.Failed;
                payment.UpdatedAtUtc = now;
                outcome = WebhookOutcome.Processed;
                message = "Payment marked as failed.";
            }
        }

        // The event is saved in the same SaveChanges as the payment update, so a retry after failure is processed again.
        // The unique EventHash index makes a concurrent duplicate fail here and be reported as Duplicate.
        db.WebhookEvents.Add(new WebhookEvent
        {
            EventHash = hash,
            EventType = eventType,
            OrderId = payment?.OrderId,
            ReceivedAtUtc = DateTime.UtcNow,
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return new WebhookResult(WebhookOutcome.Duplicate);
        }

        return new WebhookResult(outcome, message);
    }

    public static string MapOrderStatus(string? cashfreeOrderStatus) => cashfreeOrderStatus switch
    {
        "PAID" => Entities.PaymentStatus.Paid,
        "ACTIVE" => Entities.PaymentStatus.Pending,
        "TERMINATION_REQUESTED" => Entities.PaymentStatus.Pending,
        "EXPIRED" => Entities.PaymentStatus.Expired,
        "TERMINATED" => Entities.PaymentStatus.Terminated,
        _ => Entities.PaymentStatus.Unknown,
    };

    private void AddCashfreeHeaders(HttpRequestMessage request)
    {
        request.Headers.Add("x-client-id", Settings.AppId);
        request.Headers.Add("x-client-secret", Settings.SecretKey);
        request.Headers.Add("x-api-version", Settings.ApiVersion);
        request.Headers.Add("x-request-id", Guid.NewGuid().ToString());
        request.Headers.Accept.ParseAdd("application/json");
    }

    private static string DescribeGatewayFailure(System.Net.HttpStatusCode statusCode) => statusCode switch
    {
        System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden =>
            "Payment gateway authentication failed. Check the Cashfree credentials for the configured environment.",
        System.Net.HttpStatusCode.BadRequest or (System.Net.HttpStatusCode)422 =>
            "Payment gateway rejected the request.",
        _ => "Payment gateway error. Please try again.",
    };

    private static PaymentStatusResponse ToResponse(Payment payment) => new()
    {
        OrderId = payment.OrderId,
        CashfreeOrderId = payment.CashfreeOrderId,
        Status = payment.PaymentStatus,
        Amount = payment.Amount,
        Currency = payment.Currency,
        PaidAtUtc = payment.PaidAtUtc,
    };

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
