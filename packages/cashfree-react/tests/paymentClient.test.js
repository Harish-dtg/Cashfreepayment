import { describe, expect, it, vi } from 'vitest';
import { createPaymentClient, PaymentApiError } from '../src/api/paymentClient.js';

function jsonResponse(status, body) {
  return { ok: status >= 200 && status < 300, status, json: async () => body };
}

describe('createPaymentClient', () => {
  it('requires a baseUrl', () => {
    expect(() => createPaymentClient({})).toThrow(/baseUrl/);
  });

  it('posts the order to the backend route without a trailing slash duplication', async () => {
    const fetchImpl = vi.fn(async () => jsonResponse(200, { orderId: 'ORD_1', paymentSessionId: 's', environment: 'Sandbox' }));
    const client = createPaymentClient({ baseUrl: 'https://api.example.com/', fetchImpl });

    const result = await client.createOrder({ amount: 10, paymentMode: 'upi' });

    expect(result.orderId).toBe('ORD_1');
    const [url, init] = fetchImpl.mock.calls[0];
    expect(url).toBe('https://api.example.com/api/payments/cashfree/create-order');
    expect(init.method).toBe('POST');
    expect(JSON.parse(init.body)).toEqual({ amount: 10, paymentMode: 'upi' });
  });

  it('encodes the order id in the status URL', async () => {
    const fetchImpl = vi.fn(async () => jsonResponse(200, { status: 'Paid' }));
    const client = createPaymentClient({ baseUrl: 'http://localhost:5083', fetchImpl });

    await client.getStatus('ORD 1/x');

    expect(fetchImpl.mock.calls[0][0]).toBe('http://localhost:5083/api/payments/cashfree/status/ORD%201%2Fx');
  });

  it('turns backend validation errors into a readable message', async () => {
    const fetchImpl = vi.fn(async () =>
      jsonResponse(400, { errors: { PaymentMode: ["PaymentMode must be 'all' or 'upi'."] } }),
    );
    const client = createPaymentClient({ baseUrl: 'http://x', fetchImpl });

    await expect(client.createOrder({})).rejects.toMatchObject({
      name: 'PaymentApiError',
      status: 400,
      message: "PaymentMode must be 'all' or 'upi'.",
    });
  });

  it('uses the ProblemDetails title for gateway errors', async () => {
    const fetchImpl = vi.fn(async () => jsonResponse(502, { title: 'Payment gateway configuration error', detail: 'x' }));
    const client = createPaymentClient({ baseUrl: 'http://x', fetchImpl });

    const error = await client.getStatus('ORD_1').catch((e) => e);
    expect(error).toBeInstanceOf(PaymentApiError);
    expect(error.message).toBe('x');
  });
});
