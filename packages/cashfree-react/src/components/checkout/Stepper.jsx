/** Top step indicator. `steps` is [{ id, label }], `activeId` is the current step id. */
export default function Stepper({ steps, activeId }) {
  const activeIndex = Math.max(0, steps.findIndex((step) => step.id === activeId));

  return (
    <nav className="cfp-stepper" aria-label="Checkout steps">
      <ol>
        {steps.map((step, index) => {
          const state = index < activeIndex ? 'done' : index === activeIndex ? 'active' : 'upcoming';
          return (
            <li key={step.id} className={`cfp-stepper__item cfp-stepper__item--${state}`} aria-current={state === 'active' ? 'step' : undefined}>
              <span className="cfp-stepper__label">{step.label}</span>
              {index < steps.length - 1 && <span className="cfp-stepper__chevron" aria-hidden="true">›</span>}
            </li>
          );
        })}
      </ol>
    </nav>
  );
}
