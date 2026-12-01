// T013 (feature 006, US1): BrandLogo (contracts/frontend-ui.md, components.md §20).
import { render, screen } from '@testing-library/react';
import BrandLogo, { MadeWithBrand } from '../Components/BrandLogo';

const projectName = import.meta.env.VITE_PROJECT_NAME || 'Viralt';
const base = `${import.meta.env.BASE_URL}assets/brand/`;

describe('BrandLogo', () => {
  it('renders the full dark-background logo by default, with the project name as alt', () => {
    render(<BrandLogo />);
    const img = screen.getByRole('img', { name: projectName });

    expect(img).toHaveAttribute('src', `${base}viralt-logo.png`);
    expect(img).toHaveAttribute('srcset', `${base}viralt-logo.png 1x, ${base}viralt-logo@2x.png 2x`);
    // Explicit intrinsic size: no layout shift.
    expect(img).toHaveAttribute('width', '160');
    expect(img).toHaveAttribute('height', '48');
    expect(img).toHaveAttribute('decoding', 'async');
  });

  it('tone="light-bg" uses the dark-lettering files', () => {
    render(<BrandLogo tone="light-bg" />);
    const img = screen.getByRole('img', { name: projectName });

    expect(img).toHaveAttribute('src', `${base}viralt-logo-light.png`);
    expect(img.getAttribute('srcset')).toContain(`${base}viralt-logo-light@2x.png 2x`);
    expect(img).toHaveAttribute('width', '160');
    expect(img).toHaveAttribute('height', '48');
  });

  it('variant="mark" uses the symbol files (and ignores the tone)', () => {
    render(<BrandLogo variant="mark" tone="light-bg" />);
    const img = screen.getByRole('img', { name: projectName });

    expect(img).toHaveAttribute('src', `${base}viralt-mark.png`);
    expect(img).toHaveAttribute('srcset', `${base}viralt-mark.png 1x, ${base}viralt-mark@2x.png 2x`);
    expect(img).toHaveAttribute('width', '56');
    expect(img).toHaveAttribute('height', '48');
  });

  it('className controls the height and keeps the automatic width', () => {
    render(<BrandLogo className="h-10" />);
    const img = screen.getByRole('img', { name: projectName });

    expect(img).toHaveClass('h-10', 'w-auto');
  });

  it('accepts an empty alt when the name is already written next to it', () => {
    const { container } = render(<BrandLogo alt="" />);
    const img = container.querySelector('img');

    expect(img).toHaveAttribute('alt', '');
    expect(screen.queryByRole('img', { name: projectName })).not.toBeInTheDocument();
  });
});

describe('MadeWithBrand', () => {
  it('reads "<label> <project name>" and uses the logo of the requested tone', () => {
    render(<MadeWithBrand label="Feito com" tone="light-bg" />);

    expect(screen.getByText('Feito com')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: projectName })).toHaveAttribute('src', `${base}viralt-logo-light.png`);
  });
});
