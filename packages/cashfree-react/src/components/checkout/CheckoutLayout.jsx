/**
 * Two-panel checkout frame: the order summary on the left, the active step on the right.
 * Stacks vertically on small screens.
 */
export default function CheckoutLayout({ summary, stepper, children, footer }) {
  return (
    <div className="cfp-layout">
      <div className="cfp-layout__summary">{summary}</div>
      <div className="cfp-layout__main">
        {stepper && <div className="cfp-layout__stepper">{stepper}</div>}
        <div className="cfp-layout__body">{children}</div>
        {footer && <footer className="cfp-layout__footer">{footer}</footer>}
      </div>
    </div>
  );
}
