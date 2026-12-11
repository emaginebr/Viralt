import { useEffect, useState } from 'react';
import { cn } from './ui/cn';

export type BrandLogoFrameSize = 'sm' | 'md' | 'lg';

export interface BrandLogoFrameProps {
  /** Logo URL; without it (or when it fails to load) the initial of `name` is shown. */
  src?: string | null;
  name: string;
  size?: BrandLogoFrameSize;
  /** `""` (default) when the name is next to the logo. */
  alt?: string;
  className?: string;
}

const FRAME: Record<BrandLogoFrameSize, { box: string; initial: string; pad: string }> = {
  sm: { box: 'size-10 rounded-md', initial: 'text-lg', pad: 'p-0.5' },
  md: { box: 'size-14 rounded-lg', initial: 'text-2xl', pad: 'p-1' },
  lg: { box: 'size-24 rounded-lg', initial: 'text-4xl', pad: 'p-1' },
};

/**
 * Brand logo in a neutral "picture frame" (docs/design/brands.md §1): transparent, light or dark
 * logos stay legible on any background. Without logo, the initial on `bg-accent` (decorative).
 */
export const BrandLogoFrame = ({ src, name, size = 'md', alt = '', className }: BrandLogoFrameProps) => {
  const [failed, setFailed] = useState(false);
  useEffect(() => setFailed(false), [src]);
  const config = FRAME[size];

  if (!src || failed) {
    const initial = (name.trim().charAt(0) || '?').toUpperCase();
    return (
      <span
        aria-hidden="true"
        className={cn(
          'grid shrink-0 place-items-center bg-accent font-display font-bold text-accent-foreground',
          config.box,
          config.initial,
          className,
        )}
      >
        {initial}
      </span>
    );
  }

  return (
    <span className={cn('block shrink-0 border border-border bg-surface', config.box, config.pad, className)}>
      <img src={src} alt={alt} className="size-full object-contain" onError={() => setFailed(true)} />
    </span>
  );
};

export default BrandLogoFrame;
