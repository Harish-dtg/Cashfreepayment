# Cashfree Payment Gateway (.NET)

Unofficial ASP.NET Core library for Cashfree hosted checkout. It creates orders, checks payment status, verifies Cashfree webhooks, and validates UPI IDs. It is not affiliated with Cashfree Payments.

- **Package:** `Cashfree.PaymentGateway`
- **Namespace:** `Cashfree.Payments`
- **Target:** .NET 8, ASP.NET Core, Entity Framework Core with SQL Server

## Install

```powershell
dotnet add package Cashfree.PaymentGateway --version 1.0.0
```

## Setup

### 1. Add your Cashfree settings

Keep secrets out of source control. Use user-secrets in development:

```powershell
dotnet user-secrets set "Cashfree:AppId" "<your-app-id>"
dotnet user-secrets set "Cashfree:SecretKey" "<your-secret-key>"
```

`appsettings.json`:

```json
{
  "ConnectionStrings": {
    "Payments": "Server=(localdb)\\mssqllocaldb;Database=CashfreePayments;Trusted_Connection=True;"
  },
  "Cashfree": {
    "AppId": "",
    "SecretKey": "",
    "Environment": "Sandbox",
    "ApiVersion": "2026-01-01",
    "ReturnUrl": "https://your-site.example/payment/return?order_id={order_id}"
  }
}
```

| Setting | Meaning |
| --- | --- |
| `AppId`, `SecretKey` | Your Cashfree credentials. Never put these in the frontend. |
| `Environment` | `Sandbox` or `Production`. |
| `ApiVersion` | Cashfree API version sent with each request. |
| `ReturnUrl` | Where Cashfree sends the customer after payment. `{order_id}` is filled in. |

### 2. Register the module in `Program.cs`

```csharp
using Cashfree.Payments;

builder.Services.AddControllers();
builder.Services.AddCashfreePayments(
    builder.Configuration,
    options => options.UseSqlServer(builder.Configuration.GetConnectionString("Payments")));

var app = builder.Build();
app.MapControllers();
app.Run();
```

`AddCashfreePayments` validates the settings at startup, so a missing key fails fast.

### 3. Create the database

The library includes its migrations. Run them against your database:

```powershell
dotnet ef database update --project <path-to-library> --startup-project <your-api>
```

## Endpoints

The library adds these routes under `api/payments/cashfree`:

| Method | Route | Purpose |
| --- | --- | --- |
| POST | `create-order` | Creates an order with Cashfree and returns a payment session. |
| GET | `status/{orderId}` | Returns the verified payment status. |
| POST | `webhook` | Receives Cashfree webhooks. The signature is checked before anything changes. |

### Create an order

Request body:

```json
{
  "amount": 2899.00,
  "currency": "INR",
  "customerId": "GUEST",
  "customerName": "Test User",
  "customerEmail": "test@example.com",
  "customerPhone": "9876543210",
  "paymentMode": "upi"
}
```

- `paymentMode`: `upi` (default, UPI app or QR only), `card`, `netbanking`, or `all`.
- Address fields (`addressLine1`, `addressLine2`, `city`, `state`, `pincode`) are optional. They are stored for your records and are **not** sent to Cashfree.

Response: `orderId`, `paymentSessionId`, `environment`, `orderStatus`, `paymentMode`. The frontend passes `paymentSessionId` to the Cashfree JavaScript SDK.

### Check status

Returns `orderId`, `cashfreeOrderId`, `status` (`Pending`, `Paid`, `Failed`, `Expired`, `Terminated`, or `Unknown`), `amount`, `currency` and `paidAtUtc`. A status is never downgraded from `Paid`, and an amount mismatch is reported as `Unknown`, not `Paid`.

## How payment confirmation works

1. Your API creates the order and saves it as `Pending`.
2. The customer pays on Cashfree's hosted page.
3. Cashfree redirects the customer to `ReturnUrl`. The redirect alone does not prove payment.
4. The status is confirmed by a signed webhook or by a server-side status check. Only then is the order marked `Paid`.

The webhook signature is an HMAC-SHA256 of the timestamp and raw body, keyed with your secret key. Duplicate webhooks are ignored.

## Limitations

- The webhook URL must be publicly reachable. Set it in the Cashfree dashboard. For local testing, use a tunnel such as cloudflared.
- `PAYMENT_FAILED_WEBHOOK` and the Cashfree payment method codes (`upi`, `cc,dc`, `nb`) are not yet confirmed against Cashfree's current documentation.
- UPI ID checks validate the format only. They do not confirm that an account exists or can receive money.

## Licence

MIT. See `LICENSE`.
