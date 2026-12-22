"""Client for Cashfree's Payment Gateway (PG) orders API.

Your secret key stays on your server. Never send it to a browser or mobile app.
"""

import re
import uuid
from dataclasses import dataclass
from typing import Any, Optional

import requests

SANDBOX_BASE_URL = "https://sandbox.cashfree.com/pg/"
PRODUCTION_BASE_URL = "https://api.cashfree.com/pg/"
DEFAULT_API_VERSION = "2026-01-01"

PAYMENT_MODES = ("upi", "card", "netbanking", "all")

# Cashfree payment method codes for each mode. "all" sends no restriction.
_PAYMENT_METHODS = {
    "upi": "upi",
    "card": "cc,dc",
    "netbanking": "nb",
}

_ORDER_ID_PATTERN = re.compile(r"^[A-Za-z0-9_-]{3,45}$")
_PHONE_PATTERN = re.compile(r"^[0-9]{10}$")


class CashfreeError(Exception):
    """Raised when Cashfree rejects a request or cannot be reached."""

    def __init__(self, status_code: int, message: str):
        super().__init__(message)
        self.status_code = status_code
        self.message = message


@dataclass(frozen=True)
class CreatedOrder:
    order_id: str
    payment_session_id: str
    order_status: str
    payment_mode: str
    environment: str


@dataclass(frozen=True)
class OrderStatus:
    order_id: str
    cashfree_order_id: Optional[str]
    status: str
    amount: float
    currency: str


def _status_from_cashfree(order_status: Optional[str]) -> str:
    return {
        "PAID": "Paid",
        "ACTIVE": "Pending",
        "TERMINATION_REQUESTED": "Pending",
        "EXPIRED": "Expired",
        "TERMINATED": "Terminated",
    }.get(order_status or "", "Unknown")


class CashfreeClient:
    """Creates orders and checks their status with Cashfree.

    Args:
        app_id: Your Cashfree client id.
        secret_key: Your Cashfree client secret. Keep it on the server.
        environment: "Sandbox" (default) or "Production".
        return_url: Where Cashfree sends the customer after payment.
            "{order_id}" in the URL is replaced with the order id.
        api_version: Cashfree API version header.
        timeout: Request timeout in seconds.
        session: Optional requests.Session, for testing or custom retries.
    """

    def __init__(
        self,
        app_id: str,
        secret_key: str,
        environment: str = "Sandbox",
        return_url: str = "",
        api_version: str = DEFAULT_API_VERSION,
        timeout: float = 30,
        session: Optional[requests.Session] = None,
    ):
        if not app_id or not secret_key:
            raise ValueError("app_id and secret_key are required.")
        if environment not in ("Sandbox", "Production"):
            raise ValueError("environment must be 'Sandbox' or 'Production'.")
        if not return_url:
            raise ValueError("return_url is required.")

        self.app_id = app_id
        self.secret_key = secret_key
        self.environment = environment
        self.return_url = return_url
        self.api_version = api_version
        self.timeout = timeout
        self.base_url = PRODUCTION_BASE_URL if environment == "Production" else SANDBOX_BASE_URL
        self._session = session or requests.Session()

    def create_order(
        self,
        *,
        order_id: str,
        amount: float,
        customer_id: str,
        customer_name: str,
        customer_email: str,
        customer_phone: str,
        currency: str = "INR",
        payment_mode: str = "upi",
    ) -> CreatedOrder:
        """Create a Cashfree order and return the payment session for the checkout."""
        if not _ORDER_ID_PATTERN.match(order_id):
            raise ValueError("order_id must be 3 to 45 letters, digits, '_' or '-'.")
        if amount < 1 or amount > 1_000_000:
            raise ValueError("amount must be between 1 and 1,000,000.")
        if round(amount, 2) != amount:
            raise ValueError("amount can have at most two decimal places.")
        if payment_mode not in PAYMENT_MODES:
            raise ValueError("payment_mode must be upi, card, netbanking or all.")
        if not _PHONE_PATTERN.match(customer_phone):
            raise ValueError("customer_phone must be 10 digits.")

        order_meta: dict[str, Any] = {"return_url": self.return_url.replace("{order_id}", order_id)}
        if payment_mode in _PAYMENT_METHODS:
            order_meta["payment_methods"] = _PAYMENT_METHODS[payment_mode]

        body = {
            "order_id": order_id,
            "order_amount": amount,
            "order_currency": currency,
            "customer_details": {
                "customer_id": customer_id,
                "customer_name": customer_name,
                "customer_email": customer_email,
                "customer_phone": customer_phone,
            },
            "order_meta": order_meta,
        }

        data = self._request("POST", "orders", json_body=body)
        session_id = data.get("payment_session_id")
        if not session_id:
            raise CashfreeError(502, "Payment gateway did not return a payment session.")

        return CreatedOrder(
            order_id=order_id,
            payment_session_id=session_id,
            order_status=data.get("order_status") or "ACTIVE",
            payment_mode=payment_mode,
            environment=self.environment,
        )

    def get_order_status(self, order_id: str) -> OrderStatus:
        """Fetch the order from Cashfree and return its status.

        Always confirm payment with this call or with a verified webhook, never from the browser redirect alone.
        """
        if not _ORDER_ID_PATTERN.match(order_id):
            raise ValueError("order_id must be 3 to 45 letters, digits, '_' or '-'.")

        data = self._request("GET", f"orders/{order_id}")
        if data.get("order_id") != order_id:
            raise CashfreeError(502, "Payment gateway returned a different order id.")

        status = _status_from_cashfree(data.get("order_status"))
        cf_id = data.get("cf_order_id")
        return OrderStatus(
            order_id=order_id,
            cashfree_order_id=str(cf_id) if cf_id is not None else None,
            status=status,
            amount=float(data.get("order_amount") or 0),
            currency=data.get("order_currency") or "INR",
        )

    def _request(self, method: str, path: str, json_body: Optional[dict] = None) -> dict:
        headers = {
            "x-client-id": self.app_id,
            "x-client-secret": self.secret_key,
            "x-api-version": self.api_version,
            "x-request-id": str(uuid.uuid4()),
            "Accept": "application/json",
        }
        try:
            response = self._session.request(
                method,
                self.base_url + path,
                headers=headers,
                json=json_body,
                timeout=self.timeout,
            )
        except requests.RequestException as exc:
            raise CashfreeError(503, "Payment gateway is unreachable. Please try again.") from exc

        if response.status_code in (401, 403):
            raise CashfreeError(
                response.status_code,
                "Payment gateway authentication failed. Check the Cashfree credentials for the configured environment.",
            )
        if response.status_code >= 400:
            raise CashfreeError(response.status_code, "Payment gateway rejected the request.")

        try:
            return response.json()
        except ValueError as exc:
            raise CashfreeError(502, "Payment gateway returned an invalid response.") from exc
