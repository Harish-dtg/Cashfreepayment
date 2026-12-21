import { describe, expect, it } from 'vitest';
import { PAYMENT_MODES, validateUpiId } from '../src/upi.js';

describe('validateUpiId', () => {
  it.each(['name@ybl', 'john.doe-99@oksbi', 'user_1@paytm', '  name@axl  '])('accepts %s', (vpa) => {
    const result = validateUpiId(vpa);
    expect(result.isValidFormat).toBe(true);
    expect(result.error).toBeNull();
    expect(result.handle).toBeTruthy();
  });

  it.each(['', '   ', null, undefined, 'noatsign', '@ybl', 'a@ybl', 'name@', 'name@ybl1', 'name@y bl', 'name@@ybl', 'na me@ybl'])(
    'rejects %j with a message',
    (vpa) => {
      const result = validateUpiId(vpa);
      expect(result.isValidFormat).toBe(false);
      expect(result.error).toEqual(expect.any(String));
      expect(result.handle).toBeNull();
    },
  );

  it('returns the lowercased handle for comparison', () => {
    expect(validateUpiId('Name@YBL').handle).toBe('ybl');
  });

  it('format validity never means payment confirmation (result has no status field)', () => {
    expect(Object.keys(validateUpiId('name@ybl')).sort()).toEqual(['error', 'handle', 'isValidFormat']);
  });

  it('exposes the supported payment modes', () => {
    expect(PAYMENT_MODES).toEqual({ ALL: 'all', UPI: 'upi', CARD: 'card', NET_BANKING: 'netbanking' });
  });
});
