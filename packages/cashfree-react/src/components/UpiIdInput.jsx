import { useEffect, useState } from 'react';
import { validateUpiId } from '../upi.js';

/**
 * Standalone UPI ID (VPA) input with format validation.
 *
 * This is NOT a payment step. It only checks that the text looks like name@bank.
 * It does not verify the account exists or can receive money, and it never confirms a payment.
 * Use it for example where your app stores a UPI ID for payouts, refunds or user profiles.
 *
 * Props:
 * - value, onChange(value): controlled usage. Uncontrolled if value is omitted.
 * - onValidityChange(isValidFormat, handle): fires whenever the format result changes.
 * - label, name, required, disabled, className
 */
export default function UpiIdInput({
  value,
  defaultValue = '',
  onChange,
  onValidityChange,
  label = 'UPI ID',
  name = 'upiId',
  required = false,
  disabled = false,
  className = '',
}) {
  const isControlled = value !== undefined;
  const [inner, setInner] = useState(defaultValue);
  const current = isControlled ? value : inner;
  const [touched, setTouched] = useState(false);

  const result = current ? validateUpiId(current) : { isValidFormat: false, handle: null, error: required ? 'Enter a UPI ID.' : null };

  useEffect(() => {
    onValidityChange?.(result.isValidFormat, result.handle);
    // Only notify when the outcome changes, not on every parent re-render.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [result.isValidFormat, result.handle]);

  const handleChange = (event) => {
    const next = event.target.value;
    if (!isControlled) setInner(next);
    onChange?.(next);
  };

  const showError = touched && result.error;

  return (
    <label className={`cfp-field ${className}`.trim()}>
      <span>{label}</span>
      <input
        name={name}
        value={current}
        onChange={handleChange}
        onBlur={() => setTouched(true)}
        placeholder="name@bank"
        autoComplete="off"
        spellCheck={false}
        disabled={disabled}
        required={required}
        aria-invalid={Boolean(showError)}
        aria-describedby={showError ? `${name}-error` : undefined}
      />
      {showError && (
        <small id={`${name}-error`} className="cfp-field__error">
          {result.error}
        </small>
      )}
      {!showError && result.isValidFormat && <small className="cfp-field__ok">Format looks valid</small>}
    </label>
  );
}
