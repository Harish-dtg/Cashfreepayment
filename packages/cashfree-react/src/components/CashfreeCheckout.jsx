import { useMemo, useState } from 'react';
import PaymentButton from './PaymentButton.jsx';
import PaymentResult from './PaymentResult.jsx';
import CheckoutLayout from './checkout/CheckoutLayout.jsx';
import OrderSummary from './checkout/OrderSummary.jsx';
import Stepper from './checkout/Stepper.jsx';
import { PAYMENT_STATES, useCashfreePayment } from '../hooks/useCashfreePayment.js';
import { PAYMENT_MODES } from '../upi.js';
import { validateAmount, validateContactDetails, validatePaymentMode } from '../validation.js';

const STEPS = [
  { id: 'contact', label: 'Contact' },
  { id: 'payment', label: 'Payment' },
];

const PAYMENT_OPTIONS = [
  { value: PAYMENT_MODES.UPI, title: 'UPI', hint: 'UPI app or QR code. No UPI ID needed.' },
  { value: PAYMENT_MODES.CARD, title: 'Card', hint: 'Credit or debit card' },
  { value: PAYMENT_MODES.NET_BANKING, title: 'Net banking', hint: 'Pay from your bank account' },
  { value: PAYMENT_MODES.ALL, title: 'All payment methods', hint: 'Every method enabled for this merchant' },
];

const EMPTY_CONTACT = { customerId: 'GUEST', customerName: '', customerEmail: '', customerPhone: '' };

/**
 * Two-step hosted checkout: Contact, then Payment (UPI, card, net banking or all methods).
 *
 * Props:
 * - merchant: { name, logoUrl?, trustLabel?, trustBadgeUrl? } shown in the left panel.
 * - order: { amount, currency?, items?, note? }. The total the customer pays.
 * - initialValues: prefill for contact fields (customerId, customerName, customerEmail, customerPhone).
 * - onOrderCreated(order): called just before the browser is sent to Cashfree.
 * - labels: optional text overrides.
 */
export default function CashfreeCheckout({ merchant = {}, order, initialValues = {}, onOrderCreated, labels = {} }) {
  const [step, setStep] = useState('contact');
  const [contact, setContact] = useState({ ...EMPTY_CONTACT, ...pick(initialValues, Object.keys(EMPTY_CONTACT)) });
  const [paymentMode, setPaymentMode] = useState(PAYMENT_MODES.UPI);
  const [errors, setErrors] = useState({});
  const { state, error, pay, reset, isBusy } = useCashfreePayment({ onRedirect: onOrderCreated });

  const amountError = useMemo(() => validateAmount(order?.amount), [order?.amount]);

  const onContactChange = (event) => {
    const { name, value } = event.target;
    setContact((current) => ({ ...current, [name]: value }));
  };

  const onContinueFromContact = () => {
    const contactErrors = validateContactDetails(contact);
    setErrors(contactErrors);
    if (Object.keys(contactErrors).length === 0) setStep('payment');
  };

  const onPayNow = () => {
    const modeError = validatePaymentMode(paymentMode);
    if (modeError || amountError) {
      setErrors({ paymentMode: modeError, amount: amountError });
      return;
    }

    pay({
      amount: Number(order.amount),
      currency: order.currency ?? 'INR',
      customerId: contact.customerId,
      customerName: contact.customerName.trim(),
      customerEmail: contact.customerEmail.trim(),
      customerPhone: contact.customerPhone,
      paymentMode,
    });
  };

  const summary = <OrderSummary merchant={merchant} order={order} />;
  const footer = labels.footer ?? 'Payments are processed securely by Cashfree.';

  if (amountError) {
    return (
      <CheckoutLayout summary={summary} footer={footer}>
        <PaymentResult kind="failed" title="Payment unavailable" message={amountError} />
      </CheckoutLayout>
    );
  }

  if (state === PAYMENT_STATES.FAILED) {
    return (
      <CheckoutLayout summary={summary} footer={footer}>
        <PaymentResult kind="failed" title={labels.failedTitle ?? 'Payment could not be started'} message={error} onRetry={reset} retryLabel="Try again" />
      </CheckoutLayout>
    );
  }

  if (isBusy) {
    return (
      <CheckoutLayout summary={summary} footer={footer}>
        <PaymentResult kind="pending" title={labels.busyTitle ?? 'Opening secure checkout'} message="Complete the payment in the checkout window." />
      </CheckoutLayout>
    );
  }

  return (
    <CheckoutLayout summary={summary} stepper={<Stepper steps={STEPS} activeId={step} />} footer={footer}>
      {step === 'contact' && (
        <form className="cfp-form" onSubmit={(event) => event.preventDefault()} noValidate>
          <h2 className="cfp-step__title">Contact details</h2>
          <p className="cfp-step__subtitle">Enter your mobile number and email to continue.</p>

          <Field label="Full name" name="customerName" value={contact.customerName} onChange={onContactChange} error={errors.customerName} />
          <Field label="Mobile number" name="customerPhone" inputMode="numeric" maxLength={10} prefix="+91" value={contact.customerPhone} onChange={onContactChange} error={errors.customerPhone} />
          <Field label="Email address" name="customerEmail" type="email" value={contact.customerEmail} onChange={onContactChange} error={errors.customerEmail} />

          <PaymentButton onClick={onContinueFromContact} label="Continue" className="cfp-button--primary" />
        </form>
      )}

      {step === 'payment' && (
        <div className="cfp-form">
          <h2 className="cfp-step__title">Payment</h2>
          <p className="cfp-step__subtitle">
            {contact.customerName} · +91 {contact.customerPhone}{' '}
            <button type="button" className="cfp-link" onClick={() => setStep('contact')}>Change</button>
          </p>

          <fieldset className="cfp-options">
            <legend className="cfp-sr-only">Payment method</legend>
            {PAYMENT_OPTIONS.map((option) => (
              <label key={option.value} className={`cfp-option ${paymentMode === option.value ? 'cfp-option--selected' : ''}`}>
                <input type="radio" name="paymentMode" value={option.value} checked={paymentMode === option.value} onChange={() => setPaymentMode(option.value)} />
                <span className="cfp-option__text">
                  <strong>{option.title}</strong>
                  <small>{option.hint}</small>
                </span>
              </label>
            ))}
          </fieldset>

          {errors.paymentMode && <small className="cfp-field__error">{errors.paymentMode}</small>}

          <PaymentButton
            onClick={onPayNow}
            label={`Pay ${formatAmount(order?.amount, order?.currency)}`}
            busyLabel="Creating order..."
            busy={isBusy}
            className="cfp-button--primary"
          />

          <button type="button" className="cfp-link cfp-link--back" onClick={() => setStep('contact')}>← Back</button>
        </div>
      )}
    </CheckoutLayout>
  );
}

function pick(source, keys) {
  return Object.fromEntries(keys.filter((key) => source[key] !== undefined).map((key) => [key, source[key]]));
}

function formatAmount(amount, currency = 'INR') {
  if (amount === undefined || amount === null || amount === '') return '';
  return new Intl.NumberFormat('en-IN', { style: 'currency', currency }).format(Number(amount));
}

function Field({ label, name, error, prefix, ...inputProps }) {
  return (
    <label className="cfp-field">
      <span>{label}</span>
      <span className="cfp-input-wrap">
        {prefix && <span className="cfp-input-prefix">{prefix}</span>}
        <input name={name} aria-invalid={Boolean(error)} {...inputProps} />
      </span>
      {error && <small className="cfp-field__error">{error}</small>}
    </label>
  );
}
