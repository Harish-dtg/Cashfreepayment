# Cashfree Payment Gateway (Python)

Unofficial Python client for Cashfree hosted checkout. It creates orders, checks payment status, verifies Cashfree webhook signatures, and validates UPI IDs. It is not affiliated with Cashfree Payments.

- **Package:** `cashfree-payment-gateway`
- **Import name:** `cashfree_payment_gateway`
- **Python:** 3.9 or newer
- **Dependency:** `requests`

The same features are available for .NET (`Cashfree.PaymentGateway` on NuGet) and React (`cashfree-payment-gateway-react` on npm).

## Install

```powershell
pip install cashfree-payment-gateway
```

## Quick start

```python
from cashfree_payment_gateway import CashfreeClient

client = CashfreeClient(
    app_id="<your-app-id>",
    secret_key="<your-secret-key>",          # keep on the server, never in the browser
    environment="Sandbox",                   # or "Production"
    return_url="https://your-site.example/payment/return?order_id={order_id}",
)

order = client.create_order(
    order_id="ORD_1001",
    amount=2899.00,
    customer_id="GUEST",
    customer_name="Test User",
    customer_email="test@example.com",
    customer_phone="9876543210",
    payment_mode="upi",                      # upi (default), card, netbanking or all
)

# Pass order.payment_session_id to the Cashfree JavaScript SDK on the page.
print(order.payment_session_id)
```

## Check payment status

```python
status = client.get_order_status("ORD_1001")
print(status.status)        # Pending, Paid, Expired, Terminated or Unknown
print(status.amount)
```

Confirm payment with this call or with a verified webhook. Do not mark an order paid from the browser redirect alone.

## Verify webhooks

Cashfree sends the signature in the `x-webhook-signature` header and the time in `x-webhook-timestamp`. Check it against the **raw** request body, before any JSON parsing.

```python
from cashfree_payment_gateway import verify_webhook_signature

def cashfree_webhook(request):
    ok = verify_webhook_signature(
        timestamp=request.headers.get("x-webhook-timestamp"),
        raw_body=request.get_data(),           # raw bytes
        signature=request.headers.get("x-webhook-signature"),
        secret_key="<your-secret-key>",
    )
    if not ok:
        return ("invalid signature", 401)
    # ...update your order from the verified event
    return ("ok", 200)
```

## Validate a UPI ID

```python
from cashfree_payment_gateway import validate_upi_id

result = validate_upi_id("name@ybl")
print(result.is_valid_format, result.handle)   # True ybl
```

This checks the **format** only (`name@bank`). It does not confirm that the account exists or can receive money.

## Payment modes

| Mode | What the customer can pay with |
| --- | --- |
| `upi` (default) | UPI app or QR code only |
| `card` | Credit and debit cards |
| `netbanking` | Net banking |
| `all` | Every method enabled for your Cashfree account |

## Errors

Failures raise `CashfreeError`, which has `status_code` and `message`:

- `401` or `403`: wrong credentials for the chosen environment.
- `502`: Cashfree returned something unexpected.
- `503`: Cashfree could not be reached.

## Limitations

- The webhook URL must be publicly reachable. Set it in the Cashfree dashboard.
- Cashfree's payment method codes (`upi`, `cc,dc`, `nb`) and the webhook event names are not yet confirmed against Cashfree's current documentation.
- This package does not store orders. Keep your own record of each order and its status.

## Licence

MIT. See `LICENSE`.
