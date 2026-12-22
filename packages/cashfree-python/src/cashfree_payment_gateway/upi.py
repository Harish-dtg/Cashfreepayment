"""UPI ID (VPA) format checks.

These checks validate the FORMAT of a UPI ID such as name@bank only. They do not confirm that
the account exists, belongs to the person, or can receive money, and a valid format is never
treated as payment confirmation. The rules match the .NET and React packages.
"""

import re
from dataclasses import dataclass
from typing import Optional

_VPA_PATTERN = re.compile(r"^[A-Za-z0-9._-]{2,256}@[A-Za-z]{2,64}$")


@dataclass(frozen=True)
class UpiValidationResult:
    is_valid_format: bool
    handle: Optional[str]
    error: Optional[str]


def validate_upi_id(value: Optional[str]) -> UpiValidationResult:
    """Check the format of a UPI ID and return its bank handle (lower-cased) when valid."""
    text = (value or "").strip()
    if not text:
        return UpiValidationResult(False, None, "Enter a UPI ID.")
    if not _VPA_PATTERN.match(text):
        return UpiValidationResult(False, None, "Enter a UPI ID in the format name@bank.")
    return UpiValidationResult(True, text.split("@", 1)[1].lower(), None)
