import base64
import hashlib
import hmac
import json
from unittest import mock

import pytest
import requests

from cashfree_payment_gateway import (
    CashfreeClient,
    CashfreeError,
    compute_signature,
    validate_upi_id,
    verify_webhook_signature,
)

SECRET = "test_secret_key"
RETURN_URL = "https://example.test/payment/return?order_id={order_id}"


# ---- UPI ----------------------------------------------------------------

@pytest.mark.parametrize("vpa", ["name@ybl", "john.doe-99@oksbi", "user_1@paytm", "  name@axl  "])
def test_valid_upi_ids(vpa):
    result = validate_upi_id(vpa)
    assert result.is_valid_format
    assert result.error is None


@pytest.mark.parametrize(
    "vpa", ["", "   ", None, "noatsign", "@ybl", "a@ybl", "name@", "name@ybl1", "name@y bl", "name@@ybl", "na me@ybl"]
)
def test_invalid_upi_ids(vpa):
    result = validate_upi_id(vpa)
    assert not result.is_valid_format
    assert result.error


def test_upi_handle_is_lower_cased():
    assert validate_upi_id("Name@YBL").handle == "ybl"


# ---- Webhook signature --------------------------------------------------

def test_signature_matches_documented_formula():
    timestamp = "1617695238078"
    body = '{"type":"PAYMENT_SUCCESS_WEBHOOK"}'
    expected = base64.b64encode(
        hmac.new(SECRET.encode(), (timestamp + body).encode(), hashlib.sha256).digest()
    ).decode()
    assert compute_signature(timestamp, body, SECRET) == expected


def test_valid_signature_is_accepted():
    body = b'{"type":"PAYMENT_SUCCESS_WEBHOOK"}'
    sig = compute_signature("1617695238078", body, SECRET)
    assert verify_webhook_signature("1617695238078", body, sig, SECRET)


def test_tampered_body_is_rejected():
    sig = compute_signature("1617695238078", b'{"amount":10}', SECRET)
    assert not verify_webhook_signature("1617695238078", b'{"amount":1000}', sig, SECRET)


@pytest.mark.parametrize("timestamp, signature", [(None, "sig"), ("", "sig"), ("123", None), ("123", "")])
def test_missing_headers_are_rejected(timestamp, signature):
    assert not verify_webhook_signature(timestamp, b"{}", signature, SECRET)


# ---- Client -------------------------------------------------------------

class FakeResponse:
    def __init__(self, status_code, payload):
        self.status_code = status_code
        self._payload = payload

    def json(self):
        if isinstance(self._payload, Exception):
            raise self._payload
        return self._payload


def make_client(response=None, error=None):
    session = mock.Mock(spec=requests.Session)
    if error is not None:
        session.request.side_effect = error
    else:
        session.request.return_value = response
    client = CashfreeClient(
        app_id="test_app",
        secret_key=SECRET,
        environment="Sandbox",
        return_url=RETURN_URL,
        session=session,
    )
    return client, session


def create_kwargs(**overrides):
    kwargs = dict(
        order_id="ORD_123",
        amount=2899.0,
        customer_id="GUEST",
        customer_name="Test User",
        customer_email="test@example.com",
        customer_phone="9876543210",
    )
    kwargs.update(overrides)
    return kwargs


def test_create_order_returns_payment_session():
    client, session = make_client(
        FakeResponse(200, {"payment_session_id": "session_x", "order_status": "ACTIVE", "order_id": "ORD_123"})
    )
    order = client.create_order(**create_kwargs(payment_mode="upi"))

    assert order.payment_session_id == "session_x"
    assert order.payment_mode == "upi"
    sent = session.request.call_args.kwargs
    assert sent["json"]["order_meta"]["payment_methods"] == "upi"
    assert sent["json"]["order_meta"]["return_url"].endswith("order_id=ORD_123")
    assert sent["headers"]["x-client-id"] == "test_app"
    assert sent["headers"]["x-client-secret"] == SECRET
    assert session.request.call_args.args[1] == "https://sandbox.cashfree.com/pg/orders"


@pytest.mark.parametrize("mode, expected", [("card", "cc,dc"), ("netbanking", "nb")])
def test_card_and_netbanking_send_method_codes(mode, expected):
    client, session = make_client(FakeResponse(200, {"payment_session_id": "s"}))
    client.create_order(**create_kwargs(payment_mode=mode))
    assert session.request.call_args.kwargs["json"]["order_meta"]["payment_methods"] == expected


def test_all_mode_sends_no_method_restriction():
    client, session = make_client(FakeResponse(200, {"payment_session_id": "s"}))
    client.create_order(**create_kwargs(payment_mode="all"))
    assert "payment_methods" not in session.request.call_args.kwargs["json"]["order_meta"]


@pytest.mark.parametrize(
    "overrides",
    [
        {"order_id": "a"},
        {"amount": 0},
        {"amount": 10.005},
        {"payment_mode": "collect"},
        {"customer_phone": "12345"},
    ],
)
def test_invalid_orders_are_rejected_before_calling_cashfree(overrides):
    client, session = make_client(FakeResponse(200, {"payment_session_id": "s"}))
    with pytest.raises(ValueError):
        client.create_order(**create_kwargs(**overrides))
    session.request.assert_not_called()


def test_status_maps_paid():
    client, _ = make_client(
        FakeResponse(200, {"order_id": "ORD_123", "order_status": "PAID", "cf_order_id": 99, "order_amount": 2899, "order_currency": "INR"})
    )
    status = client.get_order_status("ORD_123")
    assert status.status == "Paid"
    assert status.cashfree_order_id == "99"


def test_status_rejects_mismatched_order_id():
    client, _ = make_client(FakeResponse(200, {"order_id": "OTHER", "order_status": "PAID"}))
    with pytest.raises(CashfreeError) as err:
        client.get_order_status("ORD_123")
    assert err.value.status_code == 502


def test_unauthorised_gives_clear_message():
    client, _ = make_client(FakeResponse(401, {}))
    with pytest.raises(CashfreeError) as err:
        client.create_order(**create_kwargs())
    assert err.value.status_code == 401
    assert "authentication failed" in err.value.message


def test_unreachable_gateway_is_reported():
    client, _ = make_client(error=requests.ConnectionError("down"))
    with pytest.raises(CashfreeError) as err:
        client.get_order_status("ORD_123")
    assert err.value.status_code == 503


def test_production_uses_production_url():
    session = mock.Mock(spec=requests.Session)
    client = CashfreeClient("a", SECRET, environment="Production", return_url=RETURN_URL, session=session)
    assert client.base_url == "https://api.cashfree.com/pg/"


def test_invalid_environment_is_rejected():
    with pytest.raises(ValueError):
        CashfreeClient("a", SECRET, environment="Staging", return_url=RETURN_URL)
