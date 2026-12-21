export default function PaymentButton({ busy = false, disabled = false, label = 'Pay now', busyLabel = 'Processing...', onClick, className = '' }) {
  return (
    <button
      type="button"
      className={`cfp-button ${className}`.trim()}
      onClick={onClick}
      disabled={disabled || busy}
      aria-busy={busy}
    >
      {busy ? busyLabel : label}
    </button>
  );
}
