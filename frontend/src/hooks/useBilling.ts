import { useContext } from 'react';
import BillingContext from '../Contexts/BillingContext';

/** Custom hook to access the Billing context. Throws if used outside BillingProvider. */
export const useBilling = () => {
  const context = useContext(BillingContext);
  if (!context) throw new Error('useBilling must be used within a BillingProvider');
  return context;
};

/**
 * Same as `useBilling`, but returns null outside a BillingProvider: for shared components
 * (counters, badges) rendered in tests or pages that do not mount the provider.
 */
export const useOptionalBilling = () => useContext(BillingContext) ?? null;

export default useBilling;
