// Feature 018 (T027, FR-001/FR-007): no action of the plan/payment flow opens a modal. From
// `/account/plan` every action (change plan, change card, payer, cancel, pay a pending order)
// changes the route to its own page, and the pages themselves do their work in the page:
// downgrade/Free confirmation (`PUT plan`), 402 → checkout, upgrade → checkout, card change
// (`PUT subscription/card`), payer (`PUT profile`) and cancel (`DELETE subscription`).
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import AccountPlanPage from '../Pages/AccountPlanPage';
import PlanChangePage from '../Pages/PlanChangePage';
import CardChangePage from '../Pages/CardChangePage';
import PayerEditPage from '../Pages/PayerEditPage';
import CancelSubscriptionPage from '../Pages/CancelSubscriptionPage';
import { ApiError } from '../Services/apiHelpers';
import { BillingApiError } from '../Services/billingService';
import {
  FALLBACK_PAYMENTS,
  FALLBACK_PLANS,
  type BillingErrorDetails,
  type PlanPreviewInfo,
  type SubscriptionInfo,
} from '../types/billing';

vi.mock('react-i18next', () => import('./ptI18nMock'));
vi.mock('sonner', () => ({
  toast: Object.assign(vi.fn(), { success: vi.fn(), error: vi.fn(), warning: vi.fn(), info: vi.fn() }),
}));

const authMock = vi.hoisted(() => ({
  isAuthenticated: true,
  emailConfirmed: true,
  user: { userId: 7, name: 'Ana Souza', email: 'ana@example.com' },
}));
vi.mock('../hooks/useAuth', () => ({ useAuth: () => authMock, default: () => authMock }));

const billing = vi.hoisted(() => ({}) as Record<string, unknown>);
vi.mock('../hooks/useBilling', () => ({
  useBilling: () => billing,
  useOptionalBilling: () => billing,
  default: () => billing,
}));

const ok = <T extends object>(data: T): T & { sucesso: boolean; mensagem: null; erros: null } =>
  ({ sucesso: true, mensagem: null, erros: null, ...data });

const business: SubscriptionInfo = {
  planKey: 'business', planRenewsAt: '2027-01-08T12:00:00', status: 'active', billingCycle: 'monthly',
  nextDueDate: '2027-01-08', nextChargeAmount: 99.9, paymentMethod: 'credit_card',
  card: { brand: 'VISA', last4: '4242', createdAt: '2026-11-01T10:00:00' },
  scheduledPlanKey: null, cancelAtPeriodEnd: false, overdue: false, pendingOrderId: null, nextChargeOrderId: null,
  usage: { campaigns: 2, brands: 1, members: 0 },
  limits: FALLBACK_PLANS[2].limits,
};

const downgradePreview: PlanPreviewInfo = {
  changeKind: 'downgrade', listAmount: 49.9, prorationCredit: 0, prorationDays: 0, totalAmount: 0,
  minimumApplied: false, effectiveAt: '2027-01-08T12:00:00', nextChargeAmount: 49.9, nextChargeDate: '2027-01-08',
};
const upgradePreview: PlanPreviewInfo = {
  changeKind: 'upgrade', listAmount: 199.9, prorationCredit: 59.94, prorationDays: 18, totalAmount: 139.96,
  minimumApplied: false, effectiveAt: null, nextChargeAmount: 199.9, nextChargeDate: '2027-01-08',
};

const billingError = (status: number, code: string, details: Partial<BillingErrorDetails> = {}) =>
  new BillingApiError(
    new ApiError(status, 'Mensagem da API', null, code),
    { payment: null, pendingOrderId: null, requiresPayment: false, planKey: null, ...details },
  );

beforeEach(() => {
  Object.assign(billing, {
    plans: [...FALLBACK_PLANS],
    payments: { ...FALLBACK_PAYMENTS },
    subscription: { ...business, overdue: true, pendingOrderId: 30 },
    subscriptionState: 'ready',
    currentPlanKey: 'business',
    loadPlans: vi.fn(async () => undefined),
    loadSubscription: vi.fn(async () => undefined),
    getSavedCard: vi.fn(async () => ok({ card: { brand: 'VISA', last4: '4242', createdAt: '2026-11-01T10:00:00' } })),
    getProfile: vi.fn(async () => ok({ profile: { name: 'Ana Souza', cpfCnpj: '***.982.247-**' } })),
    cancelSubscription: vi.fn(async () => ok({})),
    changePlan: vi.fn(async () => ok({})),
    previewPlan: vi.fn(async (key: string) => ok({ preview: key === 'enterprise' ? upgradePreview : downgradePreview })),
    removeSavedCard: vi.fn(async () => ok({})),
    updateSubscriptionCard: vi.fn(async () => ok({ card: { brand: 'MASTERCARD', last4: '1111', createdAt: '2026-12-13T10:00:00' } })),
    updateProfile: vi.fn(async () => ok({ profile: { name: 'Ana Souza', cpfCnpj: '***.982.247-**' } })),
    listOrders: vi.fn(async () => ok({ items: [], hasMore: false })),
    getOrderPayment: vi.fn(async () => ok({ payment: null })),
    downloadBoleto: vi.fn(async () => new Blob()),
    cancelOrder: vi.fn(async () => ok({})),
  });
});

const LocationProbe = () => {
  const location = useLocation();
  return <p data-testid="location">{`${location.pathname}${location.search}`}</p>;
};

const renderAt = (url: string) =>
  render(
    <MemoryRouter initialEntries={[url]}>
      <Routes>
        <Route path="/account/plan" element={<AccountPlanPage />} />
        <Route path="/account/plan/change" element={<PlanChangePage />} />
        <Route path="/account/plan/card" element={<CardChangePage />} />
        <Route path="/account/plan/payer" element={<PayerEditPage />} />
        <Route path="/account/plan/cancel" element={<CancelSubscriptionPage />} />
        <Route path="/account/plan/checkout" element={<p data-testid="checkout">checkout</p>} />
      </Routes>
      <LocationProbe />
    </MemoryRouter>,
  );

const location = () => screen.getByTestId('location').textContent ?? '';
const noDialog = () => {
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
};

const openPlanPage = async () => {
  renderAt('/account/plan');
  await screen.findByRole('heading', { name: 'Seu plano: Business' });
  await waitFor(() => expect(billing.listOrders).toHaveBeenCalled());
};

describe('billing flow without modals — actions of /account/plan change the route', () => {
  it('"Trocar de plano" → /account/plan/change', async () => {
    await openPlanPage();
    fireEvent.click(screen.getByRole('link', { name: 'Trocar de plano' }));
    await waitFor(() => expect(location()).toBe('/account/plan/change'));
    noDialog();
  });

  it('"Trocar cartão" → /account/plan/card', async () => {
    await openPlanPage();
    fireEvent.click(within(screen.getByTestId('next-charge')).getByRole('link', { name: 'Trocar cartão' }));
    await waitFor(() => expect(location()).toBe('/account/plan/card'));
    expect(await screen.findByTestId('card-change')).toBeInTheDocument();
    noDialog();
  });

  it('"Editar" (payer) → /account/plan/payer', async () => {
    await openPlanPage();
    fireEvent.click(within(screen.getByTestId('payer-profile')).getByRole('link', { name: 'Editar' }));
    await waitFor(() => expect(location()).toMatch(/^\/account\/plan\/payer/));
    expect(await screen.findByTestId('payer-edit')).toBeInTheDocument();
    noDialog();
  });

  it('"Cancelar assinatura" → /account/plan/cancel (nothing canceled yet)', async () => {
    billing.subscription = { ...business };
    await openPlanPage();
    fireEvent.click(screen.getByRole('link', { name: 'Cancelar assinatura' }));
    await waitFor(() => expect(location()).toBe('/account/plan/cancel'));
    expect(await screen.findByTestId('cancel-subscription')).toBeInTheDocument();
    expect(billing.cancelSubscription).not.toHaveBeenCalled();
    noDialog();
  });

  it('"Pagar agora" of an overdue order → the payment step of the wizard', async () => {
    await openPlanPage();
    fireEvent.click(screen.getByRole('link', { name: 'Pagar agora' }));
    await waitFor(() => expect(location()).toBe('/account/plan/checkout?order=30'));
    noDialog();
  });
});

describe('billing flow without modals — action pages', () => {
  it('downgrade: Continuar → confirmation step on the same page → PUT plan basic', async () => {
    renderAt('/account/plan/change?plan=basic');
    await screen.findByTestId('change-preview');
    fireEvent.click(screen.getByRole('button', { name: 'Continuar' }));
    await waitFor(() => expect(location()).toBe('/account/plan/change?plan=basic&step=confirm'));
    expect(await screen.findByTestId('plan-change-confirm')).toBeInTheDocument();
    noDialog();
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Confirmar troca' }));
    });
    expect(billing.changePlan).toHaveBeenCalledWith('basic');
    await waitFor(() => expect(location()).toBe('/account/plan'));
  });

  it('Free goes through PUT plan (cancel at the period end), never DELETE nor the checkout', async () => {
    renderAt('/account/plan/change?plan=free&step=confirm');
    await screen.findByTestId('plan-change-confirm');
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Confirmar troca' }));
    });
    expect(billing.changePlan).toHaveBeenCalledWith('free');
    expect(billing.cancelSubscription).not.toHaveBeenCalled();
    expect(screen.queryByTestId('checkout')).not.toBeInTheDocument();
  });

  it('402 payment_required on PUT plan goes to the checkout of the planKey of the answer', async () => {
    billing.changePlan = vi.fn(async () => { throw billingError(402, 'payment_required', { requiresPayment: true, planKey: 'enterprise' }); });
    renderAt('/account/plan/change?plan=basic&step=confirm');
    await screen.findByTestId('plan-change-confirm');
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Confirmar troca' }));
    });
    await waitFor(() => expect(location()).toBe('/account/plan/checkout?plan=enterprise'));
  });

  it('upgrade: Continuar goes to the checkout wizard, nothing is changed here', async () => {
    renderAt('/account/plan/change');
    await screen.findByTestId('plan-change');
    fireEvent.click(screen.getByRole('radio', { name: /^Enterprise/ }));
    await screen.findByTestId('change-preview');
    fireEvent.click(screen.getByRole('button', { name: 'Continuar' }));
    await waitFor(() => expect(location()).toBe('/account/plan/checkout?plan=enterprise'));
    expect(billing.changePlan).not.toHaveBeenCalled();
  });

  it('card change: PUT subscription/card, then the "done" step, card data never in the URL', async () => {
    renderAt('/account/plan/card');
    await screen.findByTestId('card-change');
    const set = (key: string, value: string) => {
      const element = document.getElementById(`change-card-${key}`);
      if (!element) throw new Error(`#change-card-${key} not found`);
      fireEvent.change(element, { target: { value } });
    };
    set('number', '4111111111111111');
    set('holderName', 'ana souza');
    set('expiry', '12/30');
    set('ccv', '123');
    set('ownerCpfCnpj', '52998224725');
    set('postalCode', '01001000');
    set('addressNumber', '10');
    set('phone', '11999998888');
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Salvar cartão' }));
    });
    expect(billing.updateSubscriptionCard).toHaveBeenCalledWith(
      expect.objectContaining({ number: '4111111111111111' }),
      expect.objectContaining({ cpfCnpj: '52998224725' }),
      true,
    );
    expect(await screen.findByRole('heading', { name: 'Cartão atualizado' })).toBeInTheDocument();
    expect(location()).toBe('/account/plan/card?step=done');
    expect(location()).not.toContain('4111');
    noDialog();
  });

  it('payer page: PUT profile and back to "Meu plano"', async () => {
    renderAt('/account/plan/payer');
    await screen.findByTestId('payer-edit');
    fireEvent.change(document.getElementById('edit-payer-document') as HTMLElement, { target: { value: '52998224725' } });
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Salvar dados' }));
    });
    expect(billing.updateProfile).toHaveBeenCalledWith({ name: 'Ana Souza', cpfCnpj: '52998224725' });
    await waitFor(() => expect(location()).toBe('/account/plan'));
  });

  it('cancel page: "Manter meu plano" does nothing, "Cancelar assinatura" cancels and goes back', async () => {
    billing.subscription = { ...business };
    renderAt('/account/plan/cancel');
    await screen.findByTestId('cancel-subscription');
    expect(screen.getByText(/continua ativo até 08\/01\/2027/)).toBeInTheDocument();
    noDialog();

    fireEvent.click(screen.getByRole('button', { name: 'Manter meu plano' }));
    await waitFor(() => expect(location()).toBe('/account/plan'));
    expect(billing.cancelSubscription).not.toHaveBeenCalled();
  });

  it('cancel page: confirming calls DELETE subscription once', async () => {
    billing.subscription = { ...business };
    renderAt('/account/plan/cancel');
    await screen.findByTestId('cancel-subscription');
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Cancelar assinatura' }));
    });
    expect(billing.cancelSubscription).toHaveBeenCalledTimes(1);
    await waitFor(() => expect(location()).toBe('/account/plan'));
  });
});
