// T017 (US1, feature 017): pricing table of the home (`/#planos`) — catalog from `GET api/Billing/plans`
// with the static fallback, buttons by login/current plan (with `returnUrl` to the checkout), the
// "Planos" link of the public header/footer and the plan-card state rules.
import type { ReactNode } from 'react';
import { render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import PricingSection from '../Pages/HomePage/PricingSection';
import Footer from '../Components/Footer';
import BillingService from '../Services/billingService';
import { checkoutUrl, planCardState, signUpForPlanUrl } from '../Components/billing/planFormat';
import { FALLBACK_PAYMENTS, FALLBACK_PLANS, type PaymentsInfo, type PlanInfo, type PlanKey } from '../types/billing';
import type { BillingLoadState } from '../Contexts/BillingContext';
import EntryActionPicker from '../Components/EntryActionPicker';
import { PAID_ONLY_ENTRY_TYPES } from '../types/billing';
import userEvent from '@testing-library/user-event';

// react-i18next: real pt texts (nested keys, `_one/_other` plurals, {{x}} interpolation).
vi.mock('react-i18next', async () => {
  const { createElement, Fragment } = await import('react');
  const translations = (await import('../../public/locales/pt/translation.json')).default as Record<string, unknown>;
  const lookup = (key: string): string | undefined => {
    const value = key.split('.').reduce<unknown>(
      (node, part) => (node && typeof node === 'object' ? (node as Record<string, unknown>)[part] : undefined),
      translations,
    );
    return typeof value === 'string' ? value : undefined;
  };
  const t = (key: string, options?: Record<string, unknown>): string => {
    let template: string | undefined;
    if (options && typeof options.count === 'number') {
      template = lookup(`${key}_${options.count === 1 ? 'one' : 'other'}`);
    }
    template = template ?? lookup(key) ?? (typeof options?.defaultValue === 'string' ? options.defaultValue : key);
    return template.replace(/\{\{(\w+)\}\}/g, (match: string, name: string) =>
      (options && name in options ? String(options[name]) : match));
  };
  const i18n = { language: 'pt', resolvedLanguage: 'pt', changeLanguage: vi.fn() };
  return {
    useTranslation: () => ({ t, i18n, ready: true }),
    Trans: ({ i18nKey }: { i18nKey: string; components?: Record<string, ReactNode> }) =>
      createElement(Fragment, null, t(i18nKey)),
  };
});

const authMock = vi.hoisted(() => ({ isAuthenticated: false, emailConfirmed: false, user: null as null | { userId: number } }));
vi.mock('../hooks/useAuth', () => ({ useAuth: () => authMock, default: () => authMock }));

interface BillingMock {
  plans: PlanInfo[];
  payments: PaymentsInfo;
  plansState: BillingLoadState;
  currentPlanKey: PlanKey | null;
  loadPlans: ReturnType<typeof vi.fn>;
}
const billingMock = vi.hoisted(() => ({}) as BillingMock);
vi.mock('../hooks/useBilling', () => ({
  useBilling: () => billingMock,
  useOptionalBilling: () => billingMock,
  default: () => billingMock,
}));

beforeEach(() => {
  authMock.isAuthenticated = false;
  authMock.emailConfirmed = false;
  authMock.user = null;
  billingMock.plans = [...FALLBACK_PLANS];
  billingMock.payments = { ...FALLBACK_PAYMENTS };
  billingMock.plansState = 'ready';
  billingMock.currentPlanKey = null;
  billingMock.loadPlans = vi.fn(async () => undefined);
});

const renderSection = () => render(<MemoryRouter><PricingSection /></MemoryRouter>);

/** The card (list item) of a plan, found by its heading. */
const card = (name: string): HTMLElement => {
  const heading = screen.getByRole('heading', { name });
  const item = heading.closest('li');
  if (!item) throw new Error(`card of ${name} not found`);
  return item;
};

describe('planCardState', () => {
  const plan = (key: PlanKey): PlanInfo => FALLBACK_PLANS.find((item) => item.key === key) as PlanInfo;

  it('visitor: every card offers sign-up; paid cards are unavailable without payments', () => {
    expect(planCardState(plan('free'), false, null, true)).toBe('visitor');
    expect(planCardState(plan('basic'), false, null, true)).toBe('visitor');
    expect(planCardState(plan('basic'), false, null, false)).toBe('unavailable');
    expect(planCardState(plan('free'), false, null, false)).toBe('visitor');
  });

  it('signed in: current, upgrade and downgrade by the plan order', () => {
    expect(planCardState(plan('business'), true, 'business', true)).toBe('current');
    expect(planCardState(plan('enterprise'), true, 'business', true)).toBe('upgrade');
    expect(planCardState(plan('basic'), true, 'business', true)).toBe('downgrade');
    expect(planCardState(plan('free'), true, 'business', true)).toBe('downgrade');
  });

  it('signed in with an unknown plan is treated as Free', () => {
    expect(planCardState(plan('free'), true, null, true)).toBe('current');
    expect(planCardState(plan('basic'), true, null, true)).toBe('upgrade');
  });

  it('the checkout URLs keep the plan and the sign-up comes back to the checkout', () => {
    expect(checkoutUrl('business')).toBe('/account/plan/checkout?plan=business');
    expect(signUpForPlanUrl('basic')).toBe(`/account/new-account?returnUrl=${encodeURIComponent('/account/plan/checkout?plan=basic')}`);
  });
});

describe('PricingSection', () => {
  it('is the #planos section, loads the catalog and shows the 4 plans in order', () => {
    renderSection();
    expect(billingMock.loadPlans).toHaveBeenCalled();
    expect(document.getElementById('planos')).toBeInTheDocument();
    const names = screen.getAllByRole('heading', { level: 3 }).map((heading) => heading.textContent);
    expect(names).toEqual(['Gratuito', 'Basic', 'Business', 'Enterprise']);
    expect(within(card('Business')).getByText('Recomendado')).toBeInTheDocument();
  });

  it('shows skeletons while loading', () => {
    billingMock.plansState = 'loading';
    renderSection();
    expect(screen.getByRole('list', { name: 'Carregando planos' })).toHaveAttribute('aria-busy', 'true');
    expect(screen.queryByRole('heading', { name: 'Business' })).not.toBeInTheDocument();
  });

  it('keeps the static catalog when the API fails', () => {
    billingMock.plansState = 'failed';
    renderSection();
    expect(screen.getByRole('heading', { name: 'Enterprise' })).toBeInTheDocument();
    expect(within(card('Gratuito')).getByText('1 campanha')).toBeInTheDocument();
    expect(within(card('Business')).getByText('Campanhas ilimitadas')).toBeInTheDocument();
  });

  it('visitor: "Começar grátis" goes to sign-up and paid plans sign up with returnUrl to the checkout', () => {
    renderSection();
    expect(within(card('Gratuito')).getByRole('link', { name: 'Começar grátis' })).toHaveAttribute('href', '/account/new-account');
    expect(within(card('Business')).getByRole('link', { name: 'Assinar o Business' }))
      .toHaveAttribute('href', `/account/new-account?returnUrl=${encodeURIComponent('/account/plan/checkout?plan=business')}`);
  });

  it('signed in on Basic: current plan box, upgrade to the checkout and change for lower plans', () => {
    authMock.isAuthenticated = true;
    authMock.emailConfirmed = true;
    authMock.user = { userId: 1 };
    billingMock.currentPlanKey = 'basic';
    renderSection();
    expect(within(card('Basic')).getByText('Seu plano atual')).toBeInTheDocument();
    expect(within(card('Basic')).queryByRole('link')).not.toBeInTheDocument();
    expect(within(card('Business')).getByRole('link', { name: 'Fazer upgrade' })).toHaveAttribute('href', '/account/plan/checkout?plan=business');
    expect(within(card('Enterprise')).getByRole('link', { name: 'Fazer upgrade' })).toHaveAttribute('href', '/account/plan/checkout?plan=enterprise');
    expect(within(card('Gratuito')).getByText('Para voltar ao Gratuito, cancele em Plano e pagamentos.')).toBeInTheDocument();
  });

  it('signed in on Enterprise: lower paid plans offer "Mudar para o …"', () => {
    authMock.isAuthenticated = true;
    billingMock.currentPlanKey = 'enterprise';
    renderSection();
    expect(within(card('Business')).getByRole('link', { name: 'Mudar para o Business' })).toHaveAttribute('href', '/account/plan/change?plan=business');
  });

  it('payments disabled: paid buttons are disabled with the explanation', () => {
    billingMock.payments = { ...FALLBACK_PAYMENTS, enabled: false };
    renderSection();
    const button = within(card('Basic')).getByRole('button', { name: 'Assinar o Basic' });
    expect(button).toBeDisabled();
    expect(within(card('Basic')).getByText('Pagamento indisponível no momento')).toBeInTheDocument();
    expect(within(card('Gratuito')).getByRole('link', { name: 'Começar grátis' })).toBeInTheDocument();
  });
});

describe('"Planos" link', () => {
  it('the footer links to /#planos', () => {
    render(<MemoryRouter><Footer /></MemoryRouter>);
    expect(screen.getByRole('link', { name: 'Planos' })).toHaveAttribute('href', '/#planos');
  });
});

describe('EntryActionPicker on the Free plan (pricing.md §5.5)', () => {
  const renderPicker = (paidOnlyTypes: readonly number[]) => {
    const onSelect = vi.fn();
    const onPaidOnlySelect = vi.fn();
    render(
      <EntryActionPicker
        open
        onOpenChange={() => undefined}
        onSelect={onSelect}
        paidOnlyTypes={paidOnlyTypes}
        onPaidOnlySelect={onPaidOnlySelect}
      />,
    );
    return { onSelect, onPaidOnlySelect };
  };

  it('marks Instagram 2, 53–57 with "Plano pago" and does not add them; "Visitar perfil" stays available', async () => {
    const user = userEvent.setup();
    const { onSelect, onPaidOnlySelect } = renderPicker(PAID_ONLY_ENTRY_TYPES);
    const follow = screen.getByRole('button', { name: /Seguir perfil/ });
    expect(follow).toHaveAttribute('aria-disabled', 'true');
    expect(within(follow).getByText('Plano pago')).toBeInTheDocument();
    expect(screen.getAllByText('Plano pago')).toHaveLength(PAID_ONLY_ENTRY_TYPES.length);

    await user.click(follow);
    expect(onSelect).not.toHaveBeenCalled();
    expect(onPaidOnlySelect).toHaveBeenCalledWith(2);

    await user.click(screen.getByRole('button', { name: /Visitar perfil/ }));
    expect(onSelect).toHaveBeenCalledWith(52);
  });

  it('paid plans (no paid-only types) show no "Plano pago"', () => {
    renderPicker([]);
    expect(screen.queryByText('Plano pago')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Seguir perfil/ })).not.toHaveAttribute('aria-disabled');
  });
});

describe('i18n of feature 017', () => {
  const keysOf = (node: unknown, prefix = ''): string[] =>
    node && typeof node === 'object'
      ? Object.entries(node as Record<string, unknown>).flatMap(([key, value]) => keysOf(value, `${prefix}${key}.`))
      : [prefix.slice(0, -1)];

  it('plans, planLimit, billing and team have the same keys in pt, en and es; TEAM_FULL is gone', async () => {
    const pt = (await import('../../public/locales/pt/translation.json')).default as Record<string, unknown>;
    const en = (await import('../../public/locales/en/translation.json')).default as Record<string, unknown>;
    const es = (await import('../../public/locales/es/translation.json')).default as Record<string, unknown>;
    for (const section of ['plans', 'planLimit', 'billing', 'team', 'invite']) {
      const ptKeys = keysOf(pt[section]).sort();
      expect(ptKeys.length).toBeGreaterThan(3);
      expect(keysOf(en[section]).sort()).toEqual(ptKeys);
      expect(keysOf(es[section]).sort()).toEqual(ptKeys);
    }
    for (const locale of [pt, en, es]) {
      expect(JSON.stringify(locale)).not.toContain('TEAM_FULL');
      expect(((locale.layout as Record<string, Record<string, string>>).nav).plans).toBeTruthy();
    }
  });
});

describe('BillingService.getPlans', () => {
  const fetchMock = vi.fn();
  beforeEach(() => {
    fetchMock.mockReset();
    vi.stubGlobal('fetch', fetchMock);
  });
  afterEach(() => { vi.unstubAllGlobals(); });

  it('normalizes and orders the catalog (null = unlimited) and the payments', async () => {
    fetchMock.mockResolvedValue(new Response(JSON.stringify({
      sucesso: true,
      plans: [
        { key: 'business', name: 'Business', price: 99.9, highlight: true, limits: { campaigns: null, brands: 10, team: true, allSocialActions: true, mcp: true, viraltBadge: false } },
        { key: 'free', name: 'Gratuito', price: 0, highlight: false, limits: { campaigns: 1, brands: 1, team: false, allSocialActions: false, mcp: false, viraltBadge: true } },
        { key: 'unknown', name: 'X', price: 1, limits: {} },
      ],
      payments: { enabled: true, methods: ['pix', 'credit_card', 'cash'], minimumChargeBrl: 5 },
    }), { status: 200, headers: { 'Content-Type': 'application/json' } }));

    const result = await new BillingService({}).getPlans();

    expect(String(fetchMock.mock.calls[0][0])).toMatch(/\/api\/Billing\/plans$/);
    expect(result.plans.map((plan) => plan.key)).toEqual(['free', 'business']);
    expect(result.plans[1].limits.campaigns).toBeNull();
    expect(result.plans[1].highlight).toBe(true);
    expect(result.payments).toEqual({ enabled: true, methods: ['pix', 'credit_card'], minimumChargeBrl: 5 });
  });
});
