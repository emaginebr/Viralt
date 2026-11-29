import { useContext } from 'react';
import ImageContext from '../Contexts/ImageContext';

/** Custom hook to access the Image context. Throws if used outside ImageProvider. */
export const useImage = () => {
  const context = useContext(ImageContext);
  if (!context) throw new Error('useImage must be used within an ImageProvider');
  return context;
};

export default useImage;
