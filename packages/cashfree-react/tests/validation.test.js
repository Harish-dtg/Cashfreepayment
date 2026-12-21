import { describe, expect, it } from 'vitest';
import { validateAmount, validateContactDetails, validatePaymentMode } from '../src/validation.js';

const CONTACT = {
  customerId: 'GUEST',
  customerName: 'Test Customer',
  customerEmail: 'customer@example.com',
  customerPhone: '9876543210',
};

describe('validateAmount', () => {
  it.each(['1', '99.5', '1000000', '10.25'])('accepts %s', (amount) => {
    expect(validateAmount(amount)).toBeNull();
  });

  it.each(['', '0', '-5', '1000001', '10.123', 'abc', undefined])('rejects %j', (amount) => {
    expect(validateAmount(amount)).toEqual(expect.any(String));
  });
});

describe('validateContactDetails', () => {
  it('accepts valid contact details', () => {
    expect(validateContactDetails(CONTACT)).toEqual({});
  });

  it.each([
    ['customerName', { customerName: 'A' }],
    ['customerEmail', { customerEmail: 'not-an-email' }],
    ['customerPhone', { customerPhone: '12345' }],
    ['customerId', { customerId: 'bad id!' }],
  ])('flags %s', (field, override) => {
    expect(validateContactDetails({ ...CONTACT, ...override })).toHaveProperty(field);
  });
});

describe('validatePaymentMode', () => {
  it('accepts all and upi', () => {
    expect(validatePaymentMode('all')).toBeNull();
    expect(validatePaymentMode('upi')).toBeNull();
  });

  it('rejects anything else', () => {
    expect(validatePaymentMode('collect')).toEqual(expect.any(String));
  });
});

