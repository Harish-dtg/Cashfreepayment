# Cashfree Payment Gateway – reusable libraries

> **Unofficial.** This is an independent open-source library by Harish. It is not affiliated with, endorsed by, or supported by Cashfree Payments. Use the official Cashfree documentation for API behaviour.

**Install**
- NuGet: `dotnet add package Cashfree.PaymentGateway`
- npm: `npm install cashfree-payment-gateway-react`

Licensed under the MIT License (see `LICENSE`).

```
E:\cashfree
├── Cashfree.slnx                         solution: library, tests, sample API
├── libs\
│   ├── Cashfree.Payments\                .NET class library (NuGet-ready)
│   └── Cashfree.Payments.Tests\          xUnit tests (51)
├── packages\
│   └── cashfree-react\                   React package: cashfree-payment-gateway-react (npm)
└── apps\
    ├── api\                              sample host API (uses the library)
    └── web\                              sample host React app (uses the package)
```

npm workspaces link `packages/*` and `apps/web`. Run `npm install` at the root once.

## What the libraries provide

**Backend (`Cashfree.Payments`)**
- Create order with **payment mode**: `upi` (default; UPI intent and QR only, `payment_methods=upi`), `card` (`cc,dc`), `netbanking` (`nb`), or `all` (every method enabled for the merchant). UPI collect is not offered.
- Verified status: the backend asks Cashfree for the order status. Success is never taken from the redirect.
- Webhook: HMAC-SHA256 signature check over `x-webhook-timestamp + raw body`, duplicate deliveries ignored, amount must match before marking paid.
- `UpiVpaValidator`: format-only check for a UPI ID (`name@bank`). It does not verify the account, and a valid format is never payment confirmation.
- Registration: `services.AddCashfreePayments(configuration, options => options.UseSqlServer(cs))`. The controller is discovered automatically from the library.

**Frontend (`cashfree-payment-gateway-react`)**
- `CashfreePaymentProvider` (set `apiBaseUrl`), `CashfreeCheckout` (contact form, then UPI / card / net banking / all-methods choice), `PaymentReturn` (verified result after redirect), `PaymentResult`, `PaymentButton`.
- `UpiIdInput`: a standalone UPI ID field with format validation. It is not a payment step; use it for things like stored payout IDs.
- `useCashfreePayment`, `createPaymentClient`, `validateUpiId`, `validateCheckoutForm`, `PAYMENT_MODES`.
- Styles: `import 'cashfree-payment-gateway-react/styles.css'` (every class is prefixed `cfp-`).

## Using the libraries in another app

**Backend**
```csharp
// Program.cs
builder.Services.AddCashfreePayments(builder.Configuration,
    options => options.UseSqlServer(builder.Configuration.GetConnectionString("Payments")));
```
Add a reference: `dotnet add <your-api>.csproj reference <path>\libs\Cashfree.Payments\Cashfree.Payments.csproj`.
Apply the migrations from the library with `dotnet ef database update --project libs\Cashfree.Payments --startup-project <your-api>`.

**Frontend**
```jsx
import { CashfreePaymentProvider, CashfreeCheckout, PaymentReturn, UpiIdInput } from 'cashfree-payment-gateway-react';
import 'cashfree-payment-gateway-react/styles.css';

<CashfreePaymentProvider apiBaseUrl="https://api.example.com">
  <CashfreeCheckout />                                  {/* on your checkout page */}
  <PaymentReturn orderId={orderIdFromYourRouter} />     {/* on your return route */}
</CashfreePaymentProvider>
```
Add the package with `npm install ../cashfree/packages/cashfree-react` for now, or publish it to a private registry.

## Configuration

Secrets go in user-secrets or environment variables, never in source. The API refuses to start without `Cashfree:AppId`, `Cashfree:SecretKey` and `Cashfree:ReturnUrl`.

```powershell
cd E:\cashfree\apps\api
dotnet user-secrets set "Cashfree:AppId" "<sandbox App ID>"
dotnet user-secrets set "Cashfree:SecretKey" "<sandbox Secret Key>"
```

Frontend: `apps\web\.env.development` sets `VITE_API_BASE_URL` (default `http://localhost:5083`).

## Run locally

```powershell
cd E:\cashfree\apps\api
dotnet run --launch-profile http          # http://localhost:5083, Swagger at /swagger
```
```powershell
cd E:\cashfree\apps\web
npm run dev                               # http://localhost:5173
```

## API

| Method | Path | Body / result |
|---|---|---|
| POST | `/api/payments/cashfree/create-order` | `paymentMode`: `upi` (default), `card`, `netbanking` or `all`. Address fields are optional and stored only. Returns `orderId`, `paymentSessionId`, `environment`, `paymentMode`. |
| GET | `/api/payments/cashfree/status/{orderId}` | Verified `status`: Pending, Paid, Failed, Expired, Terminated or Unknown. |
| POST | `/api/payments/cashfree/webhook` | Signed Cashfree webhook. 401 when the signature is invalid. |

## Tests

```powershell
cd E:\cashfree
dotnet test Cashfree.slnx                 # 40 backend tests
cd packages\cashfree-react
npm test                                  # 42 frontend tests (UPI rules, form rules, API client)
```

## Production checklist

- [ ] Production AppId and SecretKey in the secret store; `Cashfree:Environment=Production`.
- [ ] `ReturnUrl` and `Cors:AllowedOrigins` point to the production frontend; the API is served over HTTPS.
- [ ] Webhook URL registered in the Cashfree dashboard.
- [ ] Migrations applied to the production database.
- [ ] Confirm `PAYMENT_FAILED_WEBHOOK`, the `payment_methods=upi` order field and the webhook header names against Cashfree's current docs.
- [ ] One real low-value payment end to end, for each mode (`upi`, `card`, `netbanking`, `all`).

## Known limitations

- The sample API has no authentication. The library does not add any, so add it in your host before production.
- Format validation only checks the UPI ID's shape. To check that an account exists, you need a separate, verified provider API, and this library does not include one.
- The webhook timestamp is not checked against a freshness window yet (the timestamp unit needs confirming first).
- `apps\web` tests are not included; the component tests in the package need a DOM test setup.
- Sandbox checked end to end for an all-methods card payment (paid, verified via status). Webhooks are not yet tested (they need a public URL).
