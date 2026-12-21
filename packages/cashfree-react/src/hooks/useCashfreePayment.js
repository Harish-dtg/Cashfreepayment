import { useCallback, useRef, useState } from 'react';
import { load } from '@cashfreepayments/cashfree-js';
import { usePaymentClient } from '../context/CashfreePaymentProvider.jsx';

export const PAYMENT_STATES = Object.freeze({
  IDLE: 'idle',
  CREATING_ORDER: 'creating_order',
  OPENING_CHECKOUT: 'opening_checkout',
  REDIRECTING: 'redirecting',
  FAILED: 'failed',
});

/**
 * Pay Now flow: create the order on the backend, then open Cashfree hosted checkout.
 * Success is never decided here. The return page asks the backend for the verified status.
 *
 * @param {{ onRedirect?: (order: object) => void }} [options]
 */
export function useCashfreePayment({ onRedirect } = {}) {
  const client = usePaymentClient();
  const [state, setState] = useState(PAYMENT_STATES.IDLE);
  const [error, setError] = useState(null);
  const [order, setOrder] = useState(null);

  // A ref blocks double clicks before the next render.
  const busyRef = useRef(false);

  const pay = useCallback(
    async (details) => {
      if (busyRef.current) return;
      busyRef.current = true;
      setError(null);
      setState(PAYMENT_STATES.CREATING_ORDER);

      try {
        const created = await client.createOrder(details);
        setOrder(created);
        setState(PAYMENT_STATES.OPENING_CHECKOUT);

        const cashfree = await load({
          mode: created.environment === 'Production' ? 'production' : 'sandbox',
        });
        if (!cashfree) {
          throw new Error('Cashfree checkout is not available in this environment.');
        }

        // With redirectTarget "_self" the browser leaves the page and comes back to the return URL.
        await cashfree.checkout({
          paymentSessionId: created.paymentSessionId,
          redirectTarget: '_self',
        });
        setState(PAYMENT_STATES.REDIRECTING);
        onRedirect?.(created);
      } catch (err) {
        setError(err.message || 'Something went wrong while starting the payment.');
        setState(PAYMENT_STATES.FAILED);
      } finally {
        busyRef.current = false;
      }
    },
    [client, onRedirect],
  );

  const reset = useCallback(() => {
    setError(null);
    setOrder(null);
    setState(PAYMENT_STATES.IDLE);
  }, []);

  const isBusy =
    state === PAYMENT_STATES.CREATING_ORDER ||
    state === PAYMENT_STATES.OPENING_CHECKOUT ||
    state === PAYMENT_STATES.REDIRECTING;

  return { state, error, order, pay, reset, isBusy };
}
