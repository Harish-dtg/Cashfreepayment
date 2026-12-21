import { createContext, useContext, useMemo } from 'react';
import { createPaymentClient } from '../api/paymentClient.js';

const CashfreePaymentContext = createContext(null);

/**
 * Provides the payments API client to every component below it.
 *
 *   <CashfreePaymentProvider apiBaseUrl="https://api.example.com">
 *     <CashfreeCheckout />
 *   </CashfreePaymentProvider>
 *
 * Pass `client` instead of `apiBaseUrl` to supply your own client (for tests or custom fetch).
 */
export function CashfreePaymentProvider({ apiBaseUrl, client: providedClient, children }) {
  const client = useMemo(
    () => providedClient ?? createPaymentClient({ baseUrl: apiBaseUrl }),
    [providedClient, apiBaseUrl],
  );

  return <CashfreePaymentContext.Provider value={client}>{children}</CashfreePaymentContext.Provider>;
}

export function usePaymentClient() {
  const client = useContext(CashfreePaymentContext);
  if (!client) {
    throw new Error('Cashfree components must be wrapped in <CashfreePaymentProvider>.');
  }
  return client;
}
