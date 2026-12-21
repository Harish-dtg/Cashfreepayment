import { useEffect, useState } from 'react';
import PaymentResult from './PaymentResult.jsx';
import { usePaymentClient } from '../context/CashfreePaymentProvider.jsx';

export const STATUS_VIEWS = Object.freeze({
  Paid: { kind: 'success', title: 'Payment successful', message: 'Thank you. Your payment is confirmed.' },
  Failed: { kind: 'failed', title: 'Payment failed', message: 'The payment was not completed. You can try again.' },
  Expired: { kind: 'failed', title: 'Payment link expired', message: 'This checkout expired. Start a new payment.' },
  Terminated: { kind: 'failed', title: 'Payment cancelled', message: 'This payment was cancelled. Start a new payment.' },
  Pending: { kind: 'pending', title: 'Payment pending', message: 'We are still waiting to confirm your payment. Check back shortly.' },
  Unknown: { kind: 'pending', title: 'Payment pending', message: 'We could not confirm the payment yet. Check back shortly.' },
});

/**
 * Shows the verified result after Cashfree redirects back.
 * The host app passes `orderId` from its own router (for example the `order_id` query parameter).
 * The result comes only from the backend's status check, never from URL parameters.
 *
 * Props: `orderId`, `renderResult?({ status, view, orderId })` to fully customise output,
 * `onStatus?(status)` for analytics or navigation.
 */
export default function PaymentReturn({ orderId, renderResult, onStatus }) {
  const client = usePaymentClient();
  const [loading, setLoading] = useState(Boolean(orderId));
  const [status, setStatus] = useState(null);
  const [loadError, setLoadError] = useState(null);

  useEffect(() => {
    if (!orderId) {
      setLoading(false);
      return undefined;
    }

    let cancelled = false;
    setLoading(true);
    setLoadError(null);

    client
      .getStatus(orderId)
      .then((result) => {
        if (cancelled) return;
        setStatus(result);
        onStatus?.(result);
      })
      .catch((err) => {
        if (!cancelled) setLoadError(err.message);
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });

    return () => {
      cancelled = true;
    };
    // onStatus is intentionally not a dependency: a new inline callback must not refetch the status.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [client, orderId]);

  if (!orderId) {
    return <PaymentResult kind="failed" title="No order found" message="We could not find the payment details for this page." />;
  }

  if (loading) {
    return <PaymentResult kind="pending" title="Checking your payment" message="Please wait while we confirm the status." />;
  }

  if (loadError) {
    return <PaymentResult kind="failed" title="Could not check the payment" message={loadError} />;
  }

  const view = STATUS_VIEWS[status?.status] ?? STATUS_VIEWS.Unknown;

  if (renderResult) {
    return renderResult({ status, view, orderId });
  }

  return (
    <div className="cfp-return">
      <PaymentResult kind={view.kind} title={view.title} message={view.message} />
      <p className="cfp-return__ref">Order reference: {orderId}</p>
    </div>
  );
}
