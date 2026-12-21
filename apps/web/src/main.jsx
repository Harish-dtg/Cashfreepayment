import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import 'cashfree-payment-gateway-react/styles.css';
import App from './App.jsx';
import './index.css';

createRoot(document.getElementById('root')).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
