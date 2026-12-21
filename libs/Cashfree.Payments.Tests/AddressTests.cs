using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text;
using Cashfree.Payments.Configuration;
using Cashfree.Payments.Data;
using Cashfree.Payments.DTOs;
using Cashfree.Payments.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Cashfree.Payments.Tests;

public class AddressValidationTests
{
    private static CreatePaymentRequest Valid() => new()
    {
        Amount = 100m,
        CustomerId = "GUEST",
        CustomerName = "Test Customer",
        CustomerEmail = "customer@example.com",
        CustomerPhone = "9876543210",
        AddressLine1 = "12 MG Road",
        City = "Bengaluru",
        State = "Karnataka",
        Pincode = "560001",
    };

    private static List<ValidationResult> Validate(CreatePaymentRequest request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void ValidAddress_Passes()
    {
        Assert.Empty(Validate(Valid()));
    }

    [Theory]
    [InlineData("012345")]   // cannot start with 0
    [InlineData("12345")]    // too short
    [InlineData("1234567")]  // too long
    [InlineData("12a456")]   // not digits
    public void BadPincode_IsRejected(string pincode)
    {
        var request = Valid();
        request.Pincode = pincode;
        Assert.Contains(Validate(request), r => r.MemberNames.Contains(nameof(CreatePaymentRequest.Pincode)));
    }

    [Fact]
    public void Address_IsOptional()
    {
        var request = new CreatePaymentRequest { Amount = 100m, CustomerId = "GUEST", CustomerName = "Test Customer", CustomerEmail = "customer@example.com", CustomerPhone = "9876543210" };
        Assert.Empty(Validate(request));
    }

    [Fact]
    public void EmptyPincode_IsAllowed()
    {
        var request = Valid();
        request.Pincode = "";
        Assert.Empty(Validate(request));
    }

    [Fact]
    public void AddressLine2_IsOptional()
    {
        var request = Valid();
        request.AddressLine2 = null;
        Assert.Empty(Validate(request));
    }
}

public class AddressPersistenceTests
{
    [Fact]
    public async Task CreateOrder_StoresAddress_AndDoesNotSendItToCashfree()
    {
        var db = new PaymentsDbContext(new DbContextOptionsBuilder<PaymentsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
        var handler = new CapturingHandler();
        var service = new CashfreePaymentService(
            new FakeFactory(handler),
            db,
            Options.Create(new CashfreeSettings
            {
                AppId = "test_app",
                SecretKey = "test_secret",
                ReturnUrl = "http://localhost:5173/payment/return?order_id={order_id}",
            }),
            NullLogger<CashfreePaymentService>.Instance);

        await service.CreateOrderAsync(new CreatePaymentRequest
        {
            Amount = 50m,
            CustomerId = "GUEST",
            CustomerName = "Test Customer",
            CustomerEmail = "customer@example.com",
            CustomerPhone = "9876543210",
            AddressLine1 = "  12 MG Road  ",
            AddressLine2 = "Floor 2",
            City = " Bengaluru ",
            State = "Karnataka",
            Pincode = "560001",
        }, default);

        var saved = await db.Payments.SingleAsync();
        Assert.Equal("12 MG Road", saved.AddressLine1);
        Assert.Equal("Floor 2", saved.AddressLine2);
        Assert.Equal("Bengaluru", saved.City);
        Assert.Equal("560001", saved.Pincode);

        Assert.DoesNotContain("560001", handler.LastBody ?? string.Empty);
        Assert.DoesNotContain("12 MG Road", handler.LastBody ?? string.Empty);
    }

    private sealed class FakeFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false)
        {
            BaseAddress = new Uri("https://sandbox.cashfree.com/pg/"),
        };
    }
}
