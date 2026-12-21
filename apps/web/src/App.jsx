import { BrowserRouter, Route, Routes, useSearchParams } from 'react-router-dom';
import { CashfreeCheckout, CashfreePaymentProvider, PaymentReturn, UpiIdInput } from 'cashfree-payment-gateway-react';
import 'cashfree-payment-gateway-react/styles.css';
import { useState } from 'react';

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5083';

// Demo merchant and order. In a real app these come from your own cart or order service.
const MERCHANT = {
  name: 'Demo Store',
  trustLabel: 'Verified merchant',
};

const ORDER = {
  amount: 2899,
  currency: 'INR',
  items: [{ name: 'Handloom Cotton Saree, Beige', quantity: 1, price: 2899 }],
  note: 'Delivery and taxes included.',
};

function CheckoutPage() {
  const [upiId, setUpiId] = useState('');
  const [upiValid, setUpiValid] = useState(false);

  return (
    <>
      <CashfreeCheckout merchant={MERCHANT} order={ORDER} />

      <section className="demo-upi">
        <h2>UPI ID check (format only)</h2>
        <p>Checks the format of a UPI ID. It does not verify the account or confirm a payment.</p>
        <UpiIdInput value={upiId} onChange={setUpiId} onValidityChange={(valid) => setUpiValid(valid)} />
        <p>{upiValid ? 'Format is valid.' : 'Enter a UPI ID to check its format.'}</p>
      </section>
    </>
  );
}

function ReturnPage() {
  const [searchParams] = useSearchParams();
  return <PaymentReturn orderId={searchParams.get('order_id')} />;
}

export default function App() {
  return (
    <CashfreePaymentProvider apiBaseUrl={API_BASE_URL}>
      <BrowserRouter>
        <main className="app-main">
          <Routes>
            <Route path="/" element={<CheckoutPage />} />
            <Route path="/payment/return" element={<ReturnPage />} />
          </Routes>
        </main>
      </BrowserRouter>
    </CashfreePaymentProvider>
  );
}
