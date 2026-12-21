# Cashfree Payment Gateway (React)

Unofficial React components and hooks for Cashfree hosted checkout. The package gives you a checkout form (contact, then payment method), a return page that shows the verified result, and a UPI ID format checker. It is not affiliated with Cashfree Payments.

- **Package:** `cashfree-payment-gateway-react`
- **Peer dependencies:** React 18 or newer
- **Uses:** `@cashfreepayments/cashfree-js` for the Cashfree redirect

The React code never sees your Cashfree secret. It only calls your own backend, which talks to Cashfree. Use the matching .NET package, `Cashfree.PaymentGateway`, on the server.

## Install

```powershell
npm install cashfree-payment-gateway-react
```

## Quick start

### 1. Wrap your app in the provider

Point it at your backend:

```javascript
import { CashfreePaymentProvider } from 'cashfree-payment-gateway-react';
import 'cashfree-payment-gateway-react/styles.css';

export default function App() {
  return (
    <CashfreePaymentProvider apiBaseUrl="https://localhost:5083">
      {/* your routes */}
    </CashfreePaymentProvider>
  );
}
```

### 2. Show the checkout

```javascript
import { CashfreeCheckout } from 'cashfree-payment-gateway-react';

const merchant = { name: 'Demo Store', trustLabel: 'Verified merchant' };
const order = { amount: 2899, currency: 'INR', items: [{ name: 'Handloom Saree', quantity: 1, price: 2899 }] };

export function CheckoutPage() {
  return <CashfreeCheckout merchant={merchant} order={order} />;
}
```

What the customer sees:

1. **Contact:** name, 10-digit mobile number, email.
2. **Payment:** UPI (default), Card, Net banking, or All payment methods. Choosing a method sends the matching `paymentMode` to your backend, which creates the order and opens Cashfree's hosted page.

Props:

| Prop | Purpose |
| --- | --- |
| `merchant` | `{ name, logoUrl?, trustLabel? }` shown in the left panel. |
| `order` | `{ amount, currency?, items?, note? }`. `amount` is the total in rupees. |
| `initialValues` | Optional prefill for `customerName`, `customerPhone`, `customerEmail`. |
| `onOrderCreated` | Called just before the browser goes to Cashfree. |
| `labels` | Optional text overrides. |

### 3. Handle the return page

Cashfree sends the customer back to the `ReturnUrl` you configured on the backend, which includes `order_id`. Show the verified result there:

```javascript
import { PaymentReturn } from 'cashfree-payment-gateway-react';

export function ReturnPage() {
  const orderId = new URLSearchParams(window.location.search).get('order_id');
  return <PaymentReturn orderId={orderId} />;
}
```

`PaymentReturn` asks your backend for the status. It does not trust the URL. It shows a success, failure, pending or expired message.

## UPI ID checker

`UpiIdInput` checks the **format** of a UPI ID (for example `name@bank`). It is not a payment step, and a valid format does not confirm payment or that an account exists.

```javascript
import { UpiIdInput, validateUpiId } from 'cashfree-payment-gateway-react';

const result = validateUpiId('name@ybl');
// { isValidFormat: true, handle: 'ybl', error: null }
```

## Exports

| Export | What it is |
| --- | --- |
| `CashfreePaymentProvider` | Context provider. Set `apiBaseUrl` or pass your own `client`. |
| `CashfreeCheckout` | The two-step checkout form. |
| `PaymentReturn` | Shows the verified result after the redirect. |
| `PaymentResult`, `PaymentButton` | Building blocks for your own screens. |
| `CheckoutLayout`, `OrderSummary`, `Stepper` | The checkout layout pieces. |
| `UpiIdInput`, `validateUpiId` | UPI ID format checks. |
| `PAYMENT_MODES` | `UPI`, `CARD`, `NET_BANKING`, `ALL`. |
| `validateAmount`, `validateContactDetails`, `validatePaymentMode` | Input checks that mirror the backend rules. |
| `createPaymentClient`, `usePaymentClient`, `PaymentApiError` | Calls to the backend API. |
| `useCashfreePayment` | Hook that creates an order and opens checkout yourself. |

## Styling

Import `cashfree-payment-gateway-react/styles.css` once. Every class starts with `cfp-`, so it won't clash with your own CSS. Change colours with the CSS variables, for example `--cfp-accent`.

## Testing

```powershell
npm test
```

The tests cover the UPI rules, the form rules and the API client.

## Limitations

- Format validation only. It does not verify that a UPI account exists.
- The checkout redirect uses Cashfree's JavaScript SDK, which must be confirmed against Cashfree's current documentation before production.
- Set your own backend URL in production. Do not use the sandbox defaults in a live app.

## Licence

MIT. See `LICENSE`.
