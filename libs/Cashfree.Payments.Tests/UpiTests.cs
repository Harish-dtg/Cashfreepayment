using System.Net;
using System.Text;
using System.Text.Json;
using Cashfree.Payments.Configuration;
using Cashfree.Payments.Data;
using Cashfree.Payments.DTOs;
using Cashfree.Payments.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Cashfree.Payments.Tests;

public class UpiVpaValidatorTests
{
    [Theory]
    [InlineData("name@ybl")]
    [InlineData("john.doe-99@oksbi")]
    [InlineData("user_1@paytm")]
    [InlineData("  name@axl  ")]
    public void ValidFormats_AreAccepted(string vpa)
    {
        var result = UpiVpaValidator.Validate(vpa);
        Assert.True(result.IsValidFormat);
        Assert.Null(result.Error);
        Assert.NotNull(result.Handle);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("noatsign")]
    [InlineData("@ybl")]
    [InlineData("a@ybl")]            // local part too short
    [InlineData("name@")]
    [InlineData("name@ybl1")]        // handle must be letters only
    [InlineData("name@y bl")]
    [InlineData("name@@ybl")]
    [InlineData("na me@ybl")]
    public void InvalidFormats_AreRejectedWithMessage(string? vpa)
    {
        var result = UpiVpaValidator.Validate(vpa);
        Assert.False(result.IsValidFormat);
        Assert.NotNull(result.Error);
        Assert.Null(result.Handle);
    }

    [Fact]
    public void Handle_IsLowercasedForComparison()
    {
        Assert.Equal("ybl", UpiVpaValidator.Validate("Name@YBL").Handle);
    }
}

public class UpiPaymentModeTests
{
    private const string Secret = "test_secret_key";

    private static CreatePaymentRequest Request(string? mode) => new()
    {
        Amount = 99.5m,
        Currency = "INR",
        CustomerId = "CUST001",
        CustomerName = "Test Customer",
        CustomerEmail = "customer@example.com",
        CustomerPhone = "9876543210",
        PaymentMode = mode ?? PaymentModes.All,
    };

    private static (CashfreePaymentService service, PaymentsDbContext db, CapturingHandler handler) Build()
    {
        var db = new PaymentsDbContext(new DbContextOptionsBuilder<PaymentsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
        var handler = new CapturingHandler();
        var service = new CashfreePaymentService(
            new FakeHttpClientFactory(handler),
            db,
            Options.Create(new CashfreeSettings
            {
                AppId = "test_app",
                SecretKey = Secret,
                Environment = CashfreeSettings.SandboxEnvironment,
                ReturnUrl = "http://localhost:5173/payment/return?order_id={order_id}",
            }),
            NullLogger<CashfreePaymentService>.Instance);
        return (service, db, handler);
    }

    [Fact]
    public async Task UpiMode_SendsUpiPaymentMethodsToCashfree_AndStoresMode()
    {
        var (service, db, handler) = Build();

        var result = await service.CreateOrderAsync(Request(PaymentModes.Upi), default);

        Assert.Equal(PaymentModes.Upi, result.PaymentMode);
        var sent = JsonDocument.Parse(handler.LastBody!).RootElement;
        Assert.Equal("upi", sent.GetProperty("order_meta").GetProperty("payment_methods").GetString());
        Assert.Equal(PaymentModes.Upi, (await db.Payments.SingleAsync()).PaymentMode);
    }

    [Fact]
    public async Task AllMode_OmitsPaymentMethods_SoMerchantDefaultsApply()
    {
        var (service, _, handler) = Build();

        var result = await service.CreateOrderAsync(Request(PaymentModes.All), default);

        Assert.Equal(PaymentModes.All, result.PaymentMode);
        var meta = JsonDocument.Parse(handler.LastBody!).RootElement.GetProperty("order_meta");
        Assert.False(meta.TryGetProperty("payment_methods", out _));
    }

    [Fact]
    public async Task UnknownMode_IsRejectedBeforeAnyWrite()
    {
        var (service, db, _) = Build();

        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateOrderAsync(Request("collect"), default));
        Assert.Empty(db.Payments);
    }

    [Fact]
    public async Task CardMode_SendsCardMethodCodes()
    {
        var (service, _, handler) = Build();

        var result = await service.CreateOrderAsync(Request(PaymentModes.Card), default);

        Assert.Equal(PaymentModes.Card, result.PaymentMode);
        var sent = JsonDocument.Parse(handler.LastBody!).RootElement;
        Assert.Equal("cc,dc", sent.GetProperty("order_meta").GetProperty("payment_methods").GetString());
    }

    [Fact]
    public async Task NetBankingMode_SendsNetBankingCode()
    {
        var (service, _, handler) = Build();

        var result = await service.CreateOrderAsync(Request(PaymentModes.NetBanking), default);

        Assert.Equal(PaymentModes.NetBanking, result.PaymentMode);
        var sent = JsonDocument.Parse(handler.LastBody!).RootElement;
        Assert.Equal("nb", sent.GetProperty("order_meta").GetProperty("payment_methods").GetString());
    }
}

internal sealed class CapturingHandler : HttpMessageHandler
{
    public string? LastBody { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        const string json = """{"cf_order_id":1,"order_id":"x","order_status":"ACTIVE","payment_session_id":"session_x"}""";
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
