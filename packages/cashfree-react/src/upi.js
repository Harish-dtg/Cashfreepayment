/**
 * UPI helpers.
 *
 * validateUpiId checks the FORMAT of a UPI ID (VPA) such as name@bank only.
 * It does not confirm that the account exists, belongs to the person, or can receive money,
 * and a valid format is never treated as payment confirmation.
 * The rules mirror the backend's UpiVpaValidator so both sides agree.
 */

/** Payment modes accepted by the backend for checkout. */
export const PAYMENT_MODES = Object.freeze({
  /** All methods enabled for the merchant (UPI, cards, net banking, wallets). */
  ALL: 'all',
  /** UPI intent and UPI QR only. UPI collect (typing a VPA to pay) is not offered. */
  UPI: 'upi',
  /** Credit and debit cards only. */
  CARD: 'card',
  /** Net banking only. */
  NET_BANKING: 'netbanking',
});

const VPA_PATTERN = /^[A-Za-z0-9._-]{2,256}@[A-Za-z]{2,64}$/;

/**
 * @param {string | null | undefined} value
 * @returns {{ isValidFormat: boolean, handle: string | null, error: string | null }}
 */
export function validateUpiId(value) {
  const trimmed = typeof value === 'string' ? value.trim() : '';

  if (!trimmed) {
    return { isValidFormat: false, handle: null, error: 'Enter a UPI ID.' };
  }

  if (!VPA_PATTERN.test(trimmed)) {
    return { isValidFormat: false, handle: null, error: 'Enter a valid UPI ID in the form name@bank.' };
  }

  const handle = trimmed.slice(trimmed.indexOf('@') + 1).toLowerCase();
  return { isValidFormat: true, handle, error: null };
}
