import { cn } from '../ui/cn';

export type BrandLogoVariant = 'full' | 'mark';
export type BrandLogoTone = 'dark-bg' | 'light-bg';

export interface BrandLogoProps {
  /** `full` = símbolo + escrita; `mark` = só o símbolo (ignora `tone`). */
  variant?: BrandLogoVariant;
  /** `dark-bg` = escrita branca (padrão); `light-bg` = escrita escura. */
  tone?: BrandLogoTone;
  /** Controla a altura (`h-8`, `h-9`…); a largura é automática. */
  className?: string;
  /** Sobrescreve o nome acessível (use `''` quando o nome já está em texto ao lado). */
  alt?: string;
}

interface LogoFile {
  name: string;
  width: number;
  height: number;
}

/** Dimensões intrínsecas dos PNG 1x (docs/design/brand/README.md §1). */
const FILES: Record<'full-dark-bg' | 'full-light-bg' | 'mark', LogoFile> = {
  'full-dark-bg': { name: 'viralt-logo', width: 160, height: 48 },
  'full-light-bg': { name: 'viralt-logo-light', width: 160, height: 48 },
  mark: { name: 'viralt-mark', width: 56, height: 48 },
};

export const brandAssetUrl = (file: string): string =>
  `${import.meta.env.BASE_URL}assets/brand/${file}`;

/** Logomarca do Viralt (components.md §20, contracts/frontend-ui.md). */
const BrandLogo = ({ variant = 'full', tone = 'dark-bg', className, alt }: BrandLogoProps) => {
  const key = variant === 'mark' ? 'mark' : (`full-${tone}` as const);
  const file = FILES[key];
  const name = alt ?? (import.meta.env.VITE_PROJECT_NAME || 'Viralt');

  return (
    <img
      src={brandAssetUrl(`${file.name}.png`)}
      srcSet={`${brandAssetUrl(`${file.name}.png`)} 1x, ${brandAssetUrl(`${file.name}@2x.png`)} 2x`}
      alt={name}
      width={file.width}
      height={file.height}
      decoding="async"
      className={cn('block w-auto shrink-0', className ?? 'h-9')}
    />
  );
};

export interface MadeWithBrandProps {
  /** Translated "Feito com" text; the logo `alt` completes the sentence ("Feito com Viralt"). */
  label: string;
  /** Logo tone for the campaign background (`brandLogoToneFor(themeBgColor)`). */
  tone?: BrandLogoTone;
  className?: string;
}

/** "Feito com Viralt" signature of the public page and the widget (components.md §21). */
export const MadeWithBrand = ({ label, tone = 'dark-bg', className }: MadeWithBrandProps) => (
  <p className={cn('inline-flex min-h-11 items-center gap-2 px-2 text-xs text-muted-foreground', className)}>
    {label}
    <BrandLogo tone={tone} className="h-[34px]" />
  </p>
);

export default BrandLogo;
