import { useContext } from 'react';
import { BrandContext } from '../Contexts/BrandContext';

/** Custom hook to access the Brand context. Throws if used outside BrandProvider. */
export const useBrand = () => {
  const context = useContext(BrandContext);
  if (!context) throw new Error('useBrand must be used within a BrandProvider');
  return context;
};

export default useBrand;
