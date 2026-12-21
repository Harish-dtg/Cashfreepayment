/**
 * Thin client for the Cashfree payments backend. The Cashfree secret never reaches the browser.
 *
 * @param {{ baseUrl: string, fetchImpl?: typeof fetch }} options
 */
export function createPaymentClient({ baseUrl, fetchImpl = globalThis.fetch } = {}) {
  if (!baseUrl) {
    throw new Error('createPaymentClient: baseUrl is required.');
  }

  const root = baseUrl.replace(/\/$/, '');
  const apiPath = '/api/payments/cashfree';

  async function request(path, init = {}) {
    const response = await fetchImpl(`${root}${apiPath}${path}`, {
      ...init,
      headers: { Accept: 'application/json', 'Content-Type': 'application/json', ...init.headers },
    });

    const body = await response.json().catch(() => null);
    if (!response.ok) {
      throw new PaymentApiError(readErrorMessage(body, response.status), response.status);
    }
    return body;
  }

  return {
    /** @returns {Promise<{orderId: string, paymentSessionId: string, environment: string, orderStatus: string, paymentMode: string}>} */
    createOrder(details) {
      return request('/create-order', { method: 'POST', body: JSON.stringify(details) });
    },

    /** Status verified by the backend against Cashfree. Use this, not the redirect, to show the result. */
    getStatus(orderId) {
      return request(`/status/${encodeURIComponent(orderId)}`);
    },
  };
}

export class PaymentApiError extends Error {
  constructor(message, status) {
    super(message);
    this.name = 'PaymentApiError';
    this.status = status;
  }
}

function readErrorMessage(body, status) {
  if (body?.errors) {
    const firstField = Object.values(body.errors)[0];
    if (Array.isArray(firstField) && firstField.length > 0) return firstField[0];
  }
  return body?.detail || body?.title || `Request failed (${status}).`;
}
