// T025 (US2, feature 006): builder layout by the container width (docs/design/builder-layout.md).
// - the hook picks wide / medium / narrow at 1280 and 896 px (ResizeObserver mocked);
// - the horizontal stepper keeps the WAI-ARIA tabs contract and brings the active step into view;
// - the builder page switches stepper orientation and preview variant with the band.
import { useState } from 'react';
import { act, fireEvent, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { Tabs, type TabItem } from '../Components/ui/Tabs';
import {
  BUILDER_MEDIUM_MIN, BUILDER_WIDE_MIN, getBuilderBand, useContainerWidth,
} from '../hooks/useContainerWidth';
import CampaignBuilderPage from '../Pages/CampaignBuilderPage';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const mocks = vi.hoisted(() => ({
  campaign: { getCampaignById: vi.fn(), insertCampaign: vi.fn(), updateCampaign: vi.fn() },
  prize: {
    loadPrizesByCampaign: vi.fn(),
    prizes: [] as never[],
    insertPrize: vi.fn(),
    updatePrize: vi.fn(),
    deletePrize: vi.fn(),
  },
  entry: {
    insertEntryMethod: vi.fn(),
    updateEntryMethod: vi.fn(),
    reorderEntryMethods: vi.fn(),
    deleteEntryMethod: vi.fn(),
  },
}));

vi.mock('../hooks/useCampaign', () => ({ useCampaign: () => mocks.campaign }));
vi.mock('../hooks/usePrize', () => ({ usePrize: () => mocks.prize }));
vi.mock('../hooks/useCampaignEntry', () => ({ useCampaignEntry: () => mocks.entry }));
// Organizer with a confirmed e-mail: `/campaigns/new` shows the builder (stable object, one GET /me).
vi.mock('../hooks/useAuth', () => {
  const auth = {
    isAuthenticated: true,
    emailConfirmed: true,
    user: { userId: 1, name: 'Ana', email: 'ana@example.com', emailConfirmed: true },
    resendConfirmation: vi.fn(),
    loadProfile: vi.fn(async () => ({ sucesso: true, mensagem: null, erros: null, status: 200 })),
  };
  return { useAuth: () => auth, default: () => auth };
});
// Feature 014: one brand (auto-selected on a new campaign), stable object.
vi.mock('../hooks/useBrand', async () => {
  const { createBrandHookMock } = await import('./brandHookMock');
  const brand = createBrandHookMock();
  return { useBrand: () => brand, default: () => brand };
});

/** ResizeObserver that the test drives: `resize(element, width)` notifies its observers. */
class MockResizeObserver {
  static instances: MockResizeObserver[] = [];

  readonly elements = new Set<Element>();

  private readonly callback: ResizeObserverCallback;

  constructor(callback: ResizeObserverCallback) {
    this.callback = callback;
    MockResizeObserver.instances.push(this);
  }

  observe(element: Element): void {
    this.elements.add(element);
  }

  unobserve(element: Element): void {
    this.elements.delete(element);
  }

  disconnect(): void {
    this.elements.clear();
  }

  notify(element: Element, width: number): void {
    const entry = { target: element, contentRect: { width } as DOMRectReadOnly } as ResizeObserverEntry;
    this.callback([entry], this as unknown as ResizeObserver);
  }
}

const resize = (element: Element, width: number): void => {
  act(() => {
    MockResizeObserver.instances
      .filter((observer) => observer.elements.has(element))
      .forEach((observer) => observer.notify(element, width));
  });
};

const originalResizeObserver = window.ResizeObserver;

beforeEach(() => {
  MockResizeObserver.instances = [];
  window.ResizeObserver = MockResizeObserver as unknown as typeof ResizeObserver;
});

afterEach(() => {
  window.ResizeObserver = originalResizeObserver;
});

describe('getBuilderBand', () => {
  it('uses the 896 px and 1280 px limits of theme.css', () => {
    expect(BUILDER_MEDIUM_MIN).toBe(896);
    expect(BUILDER_WIDE_MIN).toBe(1280);
    expect(getBuilderBand(0)).toBe('narrow');
    expect(getBuilderBand(895)).toBe('narrow');
    expect(getBuilderBand(896)).toBe('medium');
    expect(getBuilderBand(1046)).toBe('medium');
    expect(getBuilderBand(1279)).toBe('medium');
    expect(getBuilderBand(1280)).toBe('wide');
    expect(getBuilderBand(1472)).toBe('wide');
  });
});

describe('useContainerWidth', () => {
  const Probe = () => {
    const { ref, width, band } = useContainerWidth();
    return <div ref={ref} data-testid="probe">{`${band}:${width}`}</div>;
  };

  it('starts narrow and follows the ResizeObserver width of the element', () => {
    render(<Probe />);
    const probe = screen.getByTestId('probe');
    expect(probe).toHaveTextContent('narrow:0');

    resize(probe, 1280);
    expect(probe).toHaveTextContent('wide:1280');
    resize(probe, 1279);
    expect(probe).toHaveTextContent('medium:1279');
    resize(probe, 896);
    expect(probe).toHaveTextContent('medium:896');
    resize(probe, 895);
    expect(probe).toHaveTextContent('narrow:895');
  });

  it('falls back to a single measurement without ResizeObserver', () => {
    window.ResizeObserver = undefined as unknown as typeof ResizeObserver;
    render(<Probe />);
    expect(screen.getByTestId('probe')).toHaveTextContent('narrow:0');
  });
});

const STEP_IDS = ['basic', 'entries', 'prizes', 'login', 'appearance', 'settings', 'review'];

const stepItems = (): TabItem[] => STEP_IDS.map((id, index) => ({
  id,
  label: <span>{`Step ${id}`}</span>,
  status: index === 0 ? 'complete' : undefined,
  content: <p>{`Content ${id}`}</p>,
}));

describe('Stepper (Tabs steps)', () => {
  const renderStepper = (orientation: 'horizontal' | 'vertical' = 'horizontal') => {
    const Controlled = () => {
      const [value, setValue] = useState('basic');
      return (
        <Tabs items={stepItems()} label="Passos" value={value} onValueChange={setValue} orientation={orientation} steps />
      );
    };
    return render(<Controlled />);
  };

  it('horizontal: role="tablist", aria-orientation, aria-selected and arrow keys', async () => {
    const user = userEvent.setup();
    renderStepper('horizontal');

    const list = screen.getByRole('tablist', { name: 'Passos' });
    expect(list).toHaveAttribute('aria-orientation', 'horizontal');
    const tabs = within(list).getAllByRole('tab');
    expect(tabs).toHaveLength(7);
    expect(tabs[0]).toHaveAttribute('aria-selected', 'true');
    expect(tabs[1]).toHaveAttribute('aria-selected', 'false');

    // One-line pill, ≥ 44 px target.
    expect(tabs[1].className).toContain('whitespace-nowrap');
    expect(tabs[1].className).toContain('min-h-11');

    await user.click(tabs[0]);
    await user.keyboard('{ArrowRight}');
    expect(tabs[1]).toHaveFocus();
    expect(tabs[1]).toHaveAttribute('aria-selected', 'true');
    expect(screen.getByText('Content entries')).toBeVisible();

    // ↓ does nothing in a horizontal list.
    await user.keyboard('{ArrowDown}');
    expect(tabs[1]).toHaveFocus();

    await user.keyboard('{End}');
    expect(tabs[6]).toHaveAttribute('aria-selected', 'true');
    await user.keyboard('{ArrowLeft}');
    expect(tabs[5]).toHaveAttribute('aria-selected', 'true');
  });

  it('changing step calls scrollIntoView on the active tab (nearest, no page jump sideways)', async () => {
    const user = userEvent.setup();
    renderStepper('horizontal');
    const tabs = screen.getAllByRole('tab');
    const spies = tabs.map((tab) => {
      const spy = vi.fn();
      Object.defineProperty(tab, 'scrollIntoView', { value: spy, configurable: true });
      return spy;
    });

    await user.click(tabs[3]);
    expect(spies[3]).toHaveBeenCalledWith(expect.objectContaining({ block: 'nearest', inline: 'nearest' }));
    expect(spies.filter((spy, index) => index !== 3 && spy.mock.calls.length > 0)).toHaveLength(0);

    await user.keyboard('{ArrowRight}');
    expect(spies[4]).toHaveBeenCalledTimes(1);
  });

  it('vertical: aria-orientation="vertical", ↑/↓ move and no scrollIntoView', async () => {
    const user = userEvent.setup();
    renderStepper('vertical');
    const list = screen.getByRole('tablist');
    expect(list).toHaveAttribute('aria-orientation', 'vertical');
    const tabs = within(list).getAllByRole('tab');
    const spy = vi.fn();
    tabs.forEach((tab) => Object.defineProperty(tab, 'scrollIntoView', { value: spy, configurable: true }));

    await user.click(tabs[0]);
    await user.keyboard('{ArrowDown}');
    expect(tabs[1]).toHaveAttribute('aria-selected', 'true');
    expect(spy).not.toHaveBeenCalled();
  });

  it('shows the edge fade only while there are hidden steps on that side', () => {
    renderStepper('horizontal');
    const list = screen.getByRole('tablist');
    expect(screen.queryByTestId('stepper-fade-end')).not.toBeInTheDocument();

    Object.defineProperty(list, 'scrollWidth', { value: 1203, configurable: true });
    Object.defineProperty(list, 'clientWidth', { value: 343, configurable: true });
    fireEvent.scroll(list);
    expect(screen.getByTestId('stepper-fade-end')).toBeInTheDocument();
    expect(screen.queryByTestId('stepper-fade-start')).not.toBeInTheDocument();

    Object.defineProperty(list, 'scrollLeft', { value: 860, configurable: true, writable: true });
    fireEvent.scroll(list);
    expect(screen.queryByTestId('stepper-fade-end')).not.toBeInTheDocument();
    expect(screen.getByTestId('stepper-fade-start')).toBeInTheDocument();
  });

  it('keeps the sr-only status inside a relative tab (no page overflow)', () => {
    renderStepper('horizontal');
    const [first] = screen.getAllByRole('tab');
    expect(first.className).toContain('relative');
    expect(first).toHaveAccessibleName(/Step basic/);
  });
});

describe('CampaignBuilderPage bands', () => {
  const renderBuilder = () =>
    render(
      <MemoryRouter initialEntries={['/campaigns/new']}>
        <ConfirmProvider>
          <Routes>
            <Route path="/campaigns/new" element={<CampaignBuilderPage />} />
          </Routes>
        </ConfirmProvider>
      </MemoryRouter>,
    );

  const builderRoot = (container: HTMLElement): HTMLElement => {
    const root = container.querySelector<HTMLElement>('[data-band]');
    if (!root) throw new Error('builder root not found');
    return root;
  };

  it('narrow (< 896 px): horizontal stepper and the "Ver preview" button, no side preview', () => {
    const { container } = renderBuilder();
    resize(builderRoot(container), 704);
    expect(builderRoot(container)).toHaveAttribute('data-band', 'narrow');
    expect(screen.getByRole('tablist')).toHaveAttribute('aria-orientation', 'horizontal');
    expect(screen.getByRole('button', { name: 'campaignBuilder.preview.open' })).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'campaignBuilder.preview.regionLabel' })).not.toBeInTheDocument();
  });

  it('medium (1046 px, 1366 viewport with sidebar): horizontal stepper + side preview at 75 %', () => {
    const { container } = renderBuilder();
    resize(builderRoot(container), 1046);
    expect(builderRoot(container)).toHaveAttribute('data-band', 'medium');
    expect(screen.getByRole('tablist')).toHaveAttribute('aria-orientation', 'horizontal');
    expect(screen.queryByRole('button', { name: 'campaignBuilder.preview.open' })).not.toBeInTheDocument();
    const region = screen.getByRole('region', { name: 'campaignBuilder.preview.regionLabel' });
    expect(region.className).toContain('w-[281px]');
    expect(screen.getByTestId('campaign-preview-content').className).toContain('[zoom:0.75]');
  });

  it('wide (≥ 1280 px): vertical steps + side preview at 100 %', () => {
    const { container } = renderBuilder();
    resize(builderRoot(container), 1280);
    expect(builderRoot(container)).toHaveAttribute('data-band', 'wide');
    expect(screen.getByRole('tablist')).toHaveAttribute('aria-orientation', 'vertical');
    const region = screen.getByRole('region', { name: 'campaignBuilder.preview.regionLabel' });
    expect(region.className).toContain('w-[375px]');
    expect(screen.getByTestId('campaign-preview-content').className).toContain('[zoom:1]');
  });

  it('"Próximo" keeps the full accessible name', () => {
    renderBuilder();
    expect(screen.getByRole('button', { name: 'campaignBuilder.nextStep' })).toHaveTextContent('campaignBuilder.next');
  });
});
