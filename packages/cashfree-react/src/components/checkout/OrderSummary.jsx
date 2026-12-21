/**
 * Left-hand panel: merchant identity, order items and the total.
 *
 * Props:
 * - merchant: { name, logoUrl?, trustLabel?, trustBadgeUrl? }
 * - order: { amount, currency?, items?: [{ name, quantity?, price?, imageUrl? }], note? }
 */
export default function OrderSummary({ merchant = {}, order }) {
  const currency = order?.currency ?? 'INR';
  const formatter = new Intl.NumberFormat('en-IN', { style: 'currency', currency });
  const items = order?.items ?? [];

  return (
    <aside className="cfp-summary">
      <header className="cfp-summary__merchant">
        {merchant.logoUrl ? <img src={merchant.logoUrl} alt="" className="cfp-summary__logo" /> : <span className="cfp-summary__logo cfp-summary__logo--fallback">{merchant.name?.[0] ?? '•'}</span>}
        <div>
          <strong className="cfp-summary__name">{merchant.name}</strong>
          {merchant.trustLabel && <span className="cfp-summary__trust">{merchant.trustBadgeUrl && <img src={merchant.trustBadgeUrl} alt="" />}{merchant.trustLabel}</span>}
        </div>
      </header>

      <section className="cfp-summary__card">
        <h2 className="cfp-summary__heading">Order summary</h2>
        {items.map((item, index) => (
          <div className="cfp-summary__item" key={`${item.name}-${index}`}>
            {item.imageUrl && <img src={item.imageUrl} alt="" className="cfp-summary__thumb" />}
            <div className="cfp-summary__item-text">
              <span>{item.name}</span>
              {item.quantity && <small>Qty. {item.quantity}</small>}
            </div>
            {item.price !== undefined && <span className="cfp-summary__price">{formatter.format(item.price)}</span>}
          </div>
        ))}
        <div className="cfp-summary__total">
          <span>Total payable</span>
          <strong>{order?.amount !== undefined ? formatter.format(order.amount) : '—'}</strong>
        </div>
        {order?.note && <p className="cfp-summary__note">{order.note}</p>}
      </section>
    </aside>
  );
}
