import { PAYMENT_MODES } from './upi.js';

/** Order amount rules: 1 to 1,000,000 INR with at most two decimals. Returns an error string or null. */
export function validateAmount(amount) {
  const text = String(amount ?? '').trim();
  const value = Number(text);

  if (!text || Number.isNaN(value) || value < 1 || value > 1000000) {
    return 'Amount must be between 1 and 1,000,000.';
  }
  if (!/^\d+(\.\d{1,2})?$/.test(text)) {
    return 'Amount can have at most two decimal places.';
  }
  return null;
}

/** Contact step rules. Mirrors the backend, which remains the source of truth. */
export function validateContactDetails(details) {
  const errors = {};

  if (!/^[A-Za-z0-9_-]{1,50}$/.test(details.customerId ?? '')) {
    errors.customerId = 'Customer id may contain letters, digits, "_" and "-" only.';
  }
  if ((details.customerName ?? '').trim().length < 2) {
    errors.customerName = 'Enter the customer name.';
  }
  if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test((details.customerEmail ?? '').trim())) {
    errors.customerEmail = 'Enter a valid email address.';
  }
  if (!/^[0-9]{10}$/.test(details.customerPhone ?? '')) {
    errors.customerPhone = 'Phone must be 10 digits.';
  }

  return errors;
}

/** Payment step rule: the mode must be one the backend accepts. */
export function validatePaymentMode(mode) {
  return Object.values(PAYMENT_MODES).includes(mode) ? null : 'Choose a payment method.';
}

