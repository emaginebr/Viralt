import { createContext, useState, useCallback, useMemo, type PropsWithChildren } from 'react';
import { imageService } from '../Services/imageService';
import type { ImageUploadActionResult } from '../types/image';

interface ImageContextType {
  // State
  /** URL of the last organizer image uploaded in this session */
  userImage: string | null;
  loading: boolean;
  error: string | null;
  // Methods
  uploadImageUser: (file: Blob) => Promise<ImageUploadActionResult>;
  clearError: () => void;
}

const ImageContext = createContext<ImageContextType | undefined>(undefined);

export const ImageProvider = ({ children }: PropsWithChildren) => {
  const [userImage, setUserImage] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const uploadImageUser = useCallback(async (file: Blob): Promise<ImageUploadActionResult> => {
    try {
      setLoading(true);
      setError(null);
      const result = await imageService.uploadImageUser(file);
      if (result.sucesso && result.value) {
        setUserImage(result.value);
        return { sucesso: true, url: result.value, mensagem: result.mensagem };
      }
      const mensagem = result.mensagem || 'Upload failed';
      setError(mensagem);
      return { sucesso: false, url: null, mensagem };
    } catch (err) {
      const mensagem = err instanceof Error ? err.message : 'Upload failed';
      setError(mensagem);
      return { sucesso: false, url: null, mensagem };
    } finally {
      setLoading(false);
    }
  }, []);

  const clearError = useCallback(() => { setError(null); }, []);

  const value = useMemo<ImageContextType>(
    () => ({ userImage, loading, error, uploadImageUser, clearError }),
    [userImage, loading, error, uploadImageUser, clearError],
  );

  return <ImageContext.Provider value={value}>{children}</ImageContext.Provider>;
};

export default ImageContext;
