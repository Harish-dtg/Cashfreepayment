export default function PaymentResult({ kind = 'pending', title, message, onRetry, retryLabel = 'Try again', children }) {
  return (
    <section className={`cfp-result cfp-result--${kind}`} role="status">
      <h2 className="cfp-result__title">{title}</h2>
      {message && <p className="cfp-result__message">{message}</p>}
      {children}
      {onRetry && (
        <button type="button" className="cfp-button" onClick={onRetry}>
          {retryLabel}
        </button>
      )}
    </section>
  );
}
