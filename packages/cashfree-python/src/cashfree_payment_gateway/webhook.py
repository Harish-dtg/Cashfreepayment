"""Cashfree webhook signature verification.

Cashfree signs each webhook with HMAC-SHA256, keyed with your secret key, over the timestamp
header followed directly by the raw request body (no separator). The result is Base64 encoded.
"""

from __future__ import annotations

import base64
import hashlib
import hmac


def compute_signature(timestamp: str, raw_body: bytes | str, secret_key: str) -> str:
    """Return the expected Base64 signature for a webhook timestamp and raw body."""
    body = raw_body.decode("utf-8") if isinstance(raw_body, bytes) else raw_body
    message = (timestamp + body).encode("utf-8")
    digest = hmac.new(secret_key.encode("utf-8"), message, hashlib.sha256).digest()
    return base64.b64encode(digest).decode("ascii")


def verify_webhook_signature(
    timestamp: str | None,
    raw_body: bytes | str,
    signature: str | None,
    secret_key: str,
) -> bool:
    """Return True only if the signature matches. Missing headers always fail.

    Pass the raw body exactly as received, before any JSON parsing.
    """
    if not timestamp or not signature or not secret_key:
        return False
    expected = compute_signature(timestamp, raw_body, secret_key)
    return hmac.compare_digest(expected.encode("ascii"), signature.encode("utf-8"))
