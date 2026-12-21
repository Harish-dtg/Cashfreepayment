using System.Net;
using System.Text;
using Cashfree.Payments.Configuration;
using Cashfree.Payments.Data;
using Cashfree.Payments.DTOs;
using Cashfree.Payments.Entities;
using Cashfree.Payments.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Cashfree.Payments.Tests;

public class CashfreePaymentServiceTests
{
    private const string Secret = "test_secret_key";

    private static CreatePaymentRequest ValidRequest(decimal amount = 100m) => new()
    {
        Amount = amount,
        Currency = "INR",
        CustomerId = "CUST001",
        CustomerName = "Test Customer",
        CustomerEmail = "customer@example.com",
        CustomerPhone = "9876543210",
    };

    private static PaymentsDbContext NewDb() => new(new DbContextOptionsBuilder<PaymentsDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options);

    private static CashfreePaymentService NewService(PaymentsDbContext db, FakeHandler handler) =>
        new(
            new FakeHttpClientFactory(handler),
            db,
            Options.Create(new CashfreeSettings
            {
                AppId = "test_app",
                SecretKey = Secret,
                Environment = CashfreeSettings.SandboxEnvironment,
                ApiVersion = "2026-01-01",
                ReturnUrl = "http://localhost:5173/payment/return?order_id={order_id}",
            }),
            NullLogger<CashfreePaymentService>.Instance);

    private static string SignedWebhookBody(string type, string orderId, decimal amount, string paymentStatus) =>
        "{\"type\":\"" + type + "\",\"event_time\":\"2026-12-21T10:00:00+05:30\"," +
        "\"data\":{\"order\":{\"order_id\":\"" + orderId + "\",\"order_amount\":" + amount.ToString(System.Globalization.CultureInfo.InvariantCulture) +
        ",\"order_currency\":\"INR\"}," +
        "\"payment\":{\"cf_payment_id\":\"1453995084705707520\",\"payment_status\":\"" + paymentStatus +
        "\",\"payment_amount\":" + amount.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}}}";

    // ---- Create order ----

    [Fact]
    public async Task CreateOrder_StoresPendingPayment_AndReturnsSessionId()
    {
        await using var db = NewDb();
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK,
            """{"cf_order_id":2337667,"order_id":"ignored","order_status":"ACTIVE","payment_session_id":"session_abc"}"""));
        var service = NewService(db, handler);

        var result = await service.CreateOrderAsync(ValidRequest(), default);

        Assert.Equal("session_abc", result.PaymentSessionId);
        Assert.Equal("Sandbox", result.Environment);
        Assert.StartsWith("ORD_", result.OrderId);

        var saved = await db.Payments.SingleAsync();
        Assert.Equal(PaymentStatus.Pending, saved.PaymentStatus);
        Assert.Equal(100m, saved.Amount);
        Assert.Equal("2337667", saved.CashfreeOrderId);

        Assert.Equal("POST", handler.LastRequest!.Method.Method);
        Assert.Equal("https://sandbox.cashfree.com/pg/orders", handler.LastRequest.RequestUri!.ToString());
        Assert.Equal("test_app", handler.LastRequest.Headers.GetValues("x-client-id").Single());
        Assert.Equal(Secret, handler.LastRequest.Headers.GetValues("x-client-secret").Single());
        Assert.Equal("2026-01-01", handler.LastRequest.Headers.GetValues("x-api-version").Single());
    }

    [Fact]
    public async Task CreateOrder_AuthenticationFailure_MarksPaymentFailed_AndThrows()
    {
        await using var db = NewDb();
        var handler = new FakeHandler(_ => Json(HttpStatusCode.Unauthorized, """{"message":"invalid credentials"}"""));
        var service = NewService(db, handler);

        var ex = await Assert.ThrowsAsync<CashfreeApiException>(() => service.CreateOrderAsync(ValidRequest(), default));

        Assert.Equal(401, ex.StatusCode);
        Assert.DoesNotContain("invalid credentials", ex.Message); // gateway text is not echoed to the client
        Assert.Equal(PaymentStatus.Failed, (await db.Payments.SingleAsync()).PaymentStatus);
    }

    [Fact]
    public async Task CreateOrder_AmountWithMoreThanTwoDecimals_IsRejectedBeforeAnyWrite()
    {
        await using var db = NewDb();
        var service = NewService(db, new FakeHandler(_ => Json(HttpStatusCode.OK, "{}")));

        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateOrderAsync(ValidRequest(10.123m), default));
        Assert.Empty(db.Payments);
    }

    // ---- Status verification ----

    [Fact]
    public async Task Status_PaidWithMatchingAmount_IsPaid()
    {
        await using var db = NewDb();
        db.Payments.Add(NewPayment("ORD_1", 100m));
        await db.SaveChangesAsync();
        var service = NewService(db, new FakeHandler(_ => Json(HttpStatusCode.OK,
            """{"order_id":"ORD_1","order_amount":100.00,"order_status":"PAID","cf_order_id":55}""")));

        var status = await service.GetVerifiedStatusAsync("ORD_1", default);

        Assert.NotNull(status);
        Assert.Equal(PaymentStatus.Paid, status!.Status);
        Assert.NotNull(status.PaidAtUtc);
    }

    [Fact]
    public async Task Status_PaidButAmountMismatch_IsNotTrustedAsPaid()
    {
        await using var db = NewDb();
        db.Payments.Add(NewPayment("ORD_2", 100m));
        await db.SaveChangesAsync();
        var service = NewService(db, new FakeHandler(_ => Json(HttpStatusCode.OK,
            """{"order_id":"ORD_2","order_amount":1.00,"order_status":"PAID"}""")));

        var status = await service.GetVerifiedStatusAsync("ORD_2", default);

        Assert.Equal(PaymentStatus.Unknown, status!.Status);
    }

    [Theory]
    [InlineData("ACTIVE", PaymentStatus.Pending)]
    [InlineData("EXPIRED", PaymentStatus.Expired)]
    [InlineData("TERMINATED", PaymentStatus.Terminated)]
    [InlineData("SOMETHING_NEW", PaymentStatus.Unknown)]
    public void MapOrderStatus_MapsCashfreeStatuses(string cashfreeStatus, string expected) =>
        Assert.Equal(expected, CashfreePaymentService.MapOrderStatus(cashfreeStatus));

    // ---- Webhooks ----

    [Fact]
    public async Task Webhook_InvalidSignature_IsRejected_AndNothingChanges()
    {
        await using var db = NewDb();
        db.Payments.Add(NewPayment("ORD_3", 100m));
        await db.SaveChangesAsync();
        var service = NewService(db, new FakeHandler(_ => throw new InvalidOperationException("no call expected")));
        var body = SignedWebhookBody("PAYMENT_SUCCESS_WEBHOOK", "ORD_3", 100m, "SUCCESS");

        var result = await service.ProcessWebhookAsync(body, "1617695238078", "bad-signature", default);

        Assert.Equal(WebhookOutcome.InvalidSignature, result.Outcome);
        Assert.Equal(PaymentStatus.Pending, (await db.Payments.SingleAsync()).PaymentStatus);
    }

    [Fact]
    public async Task Webhook_ValidSuccess_MarksPaid_ThenDuplicateIsIgnored()
    {
        await using var db = NewDb();
        db.Payments.Add(NewPayment("ORD_4", 100m));
        await db.SaveChangesAsync();
        var service = NewService(db, new FakeHandler(_ => throw new InvalidOperationException("no call expected")));
        const string timestamp = "1617695238078";
        var body = SignedWebhookBody("PAYMENT_SUCCESS_WEBHOOK", "ORD_4", 100m, "SUCCESS");
        var signature = CashfreeWebhookVerifier.ComputeSignature(timestamp, body, Secret);

        var first = await service.ProcessWebhookAsync(body, timestamp, signature, default);
        var second = await service.ProcessWebhookAsync(body, timestamp, signature, default);

        Assert.Equal(WebhookOutcome.Processed, first.Outcome);
        Assert.Equal(WebhookOutcome.Duplicate, second.Outcome);
        Assert.Equal(PaymentStatus.Paid, (await db.Payments.SingleAsync()).PaymentStatus);
        Assert.Single(db.WebhookEvents);
    }

    [Fact]
    public async Task Webhook_SuccessWithWrongAmount_DoesNotMarkPaid()
    {
        await using var db = NewDb();
        db.Payments.Add(NewPayment("ORD_5", 100m));
        await db.SaveChangesAsync();
        var service = NewService(db, new FakeHandler(_ => throw new InvalidOperationException("no call expected")));
        const string timestamp = "1617695238079";
        var body = SignedWebhookBody("PAYMENT_SUCCESS_WEBHOOK", "ORD_5", 1m, "SUCCESS");
        var signature = CashfreeWebhookVerifier.ComputeSignature(timestamp, body, Secret);

        var result = await service.ProcessWebhookAsync(body, timestamp, signature, default);

        Assert.Equal(WebhookOutcome.Ignored, result.Outcome);
        Assert.Equal(PaymentStatus.Pending, (await db.Payments.SingleAsync()).PaymentStatus);
    }

    [Fact]
    public async Task Webhook_PendingPayment_IsNotMarkedPaid()
    {
        await using var db = NewDb();
        db.Payments.Add(NewPayment("ORD_6", 100m));
        await db.SaveChangesAsync();
        var service = NewService(db, new FakeHandler(_ => throw new InvalidOperationException("no call expected")));
        const string timestamp = "1617695238080";
        var body = SignedWebhookBody("PAYMENT_SUCCESS_WEBHOOK", "ORD_6", 100m, "PENDING");
        var signature = CashfreeWebhookVerifier.ComputeSignature(timestamp, body, Secret);

        var result = await service.ProcessWebhookAsync(body, timestamp, signature, default);

        Assert.Equal(WebhookOutcome.Ignored, result.Outcome);
        Assert.Equal(PaymentStatus.Pending, (await db.Payments.SingleAsync()).PaymentStatus);
    }

    private static Payment NewPayment(string orderId, decimal amount) => new()
    {
        OrderId = orderId,
        CustomerId = "CUST001",
        CustomerName = "Test Customer",
        CustomerEmail = "customer@example.com",
        CustomerPhone = "9876543210",
        Amount = amount,
        Currency = "INR",
        PaymentStatus = PaymentStatus.Pending,
        CreatedAtUtc = DateTime.UtcNow,
        UpdatedAtUtc = DateTime.UtcNow,
    };

    private static HttpResponseMessage Json(HttpStatusCode code, string json) => new(code)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json"),
    };
}

public class CashfreeWebhookVerifierTests
{
    private const string Secret = "test_secret_key";
    private const string Body = """{"type":"PAYMENT_SUCCESS_WEBHOOK"}""";

    [Fact]
    public void ValidSignature_IsAccepted()
    {
        var signature = CashfreeWebhookVerifier.ComputeSignature("1617695238078", Body, Secret);
        Assert.True(CashfreeWebhookVerifier.IsValid("1617695238078", Body, signature, Secret));
    }

    [Fact]
    public void TamperedBody_IsRejected()
    {
        var signature = CashfreeWebhookVerifier.ComputeSignature("1617695238078", Body, Secret);
        Assert.False(CashfreeWebhookVerifier.IsValid("1617695238078", Body.Replace("SUCCESS", "FAILED"), signature, Secret));
    }

    [Fact]
    public void WrongSecret_IsRejected()
    {
        var signature = CashfreeWebhookVerifier.ComputeSignature("1617695238078", Body, "other_secret");
        Assert.False(CashfreeWebhookVerifier.IsValid("1617695238078", Body, signature, Secret));
    }

    [Fact]
    public void ChangedTimestamp_IsRejected()
    {
        var signature = CashfreeWebhookVerifier.ComputeSignature("1617695238078", Body, Secret);
        Assert.False(CashfreeWebhookVerifier.IsValid("1617695238079", Body, signature, Secret));
    }

    [Theory]
    [InlineData(null, "sig")]
    [InlineData("", "sig")]
    [InlineData("1617695238078", null)]
    [InlineData("1617695238078", "")]
    public void MissingHeaders_AreRejected(string? timestamp, string? signature) =>
        Assert.False(CashfreeWebhookVerifier.IsValid(timestamp, Body, signature, Secret));
}

internal sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public HttpRequestMessage? LastRequest { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        return Task.FromResult(respond(request));
    }
}

internal sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false)
    {
        BaseAddress = new Uri("https://sandbox.cashfree.com/pg/"),
    };
}
