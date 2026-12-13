// T027 (feature 017) + docs/design/account-plan.md ("Extrato de assinatura"): `/account/plan` —
// plan with timeline, next charge (or upgrade on Free), usage tiles (≥ 80 % and at the limit),
// saved card (remove with confirmation; change only for card subscriptions), plan change in a
// dialog with preview (downgrade scheduled, upgrade → checkout, `?change=`), cancel with
// confirmation, "Manter assinatura"/"Desfazer troca", loading skeleton and the paged payment
// history (table + phone list, empty state) with "Ver pagamento".
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import AccountPlanPage from '../Pages/AccountPlanPage';
import { toast } from 'sonner';
import { ConfirmProvider } from '../Components/ui';
import { ApiError } from '../Services/apiHelpers';
import { BillingApiError } from '../Services/billingService';
import {
  FALLBACK_PAYMENTS,
  FALLBACK_PLANS,
  type BillingErrorDetails,
  type BillingOrder,
  type PaymentCheckout,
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
  scheduledPlanKey: null, cancelAtPeriodEnd: false, overdue: false, pendingOrderId: null,
  usage: { campaigns: 12, brands: 10, members: 4 },
  limits: FALLBACK_PLANS[2].limits,
};

const order = (orderId: number, overrides: Partial<BillingOrder> = {}): BillingOrder => ({
  orderId, kind: 'renewal', planKey: 'business', amount: 99.9, paymentMethod: 'credit_card', status: 'paid',
  dueDate: '2026-11-08', paidAt: '2026-11-08T12:00:00', createdAt: '2026-11-08T12:00:00', ...overrides,
});

const downgradePreview: PlanPreviewInfo = {
  changeKind: 'downgrade', listAmount: 49.9, prorationCredit: 0, prorationDays: 0, totalAmount: 0,
  minimumApplied: false, effectiveAt: '2027-01-08T12:00:00', nextChargeAmount: 49.9, nextChargeDate: '2027-01-08',
};
const upgradePreview: PlanPreviewInfo = {
  changeKind: 'upgrade', listAmount: 199.9, prorationCredit: 59.94, prorationDays: 18, totalAmount: 139.96,
  minimumApplied: false, effectiveAt: null, nextChargeAmount: 199.9, nextChargeDate: '2027-01-08',
};

const firstPage = [
  order(30, { kind: 'subscription', status: 'pending', paymentMethod: 'pix', paidAt: null, createdAt: '2026-12-10T09:00:00' }),
  ...Array.from({ length: 9 }, (_, i) => order(29 - i)),
];

const pendingPix: PaymentCheckout = {
  orderId: 30, status: 'pending', method: 'pix', amount: 99.9, listAmount: 99.9, prorationCredit: 0, dueDate: null,
  pix: { qrCodeImage: 'data:image/png;base64,iVBORw0KGgo=', copyPaste: '000201pix', expiresAt: '2026-12-14T02:59:00' },
  boleto: null, card: null, message: null, cardSaved: null, cardSavedMessage: null,
};

beforeEach(() => {
  Object.assign(billing, {
    plans: [...FALLBACK_PLANS],
    payments: { ...FALLBACK_PAYMENTS },
    subscription: { ...business },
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
    updateSubscriptionCard: vi.fn(async () => ok({ card: null })),
    updateProfile: vi.fn(async () => ok({ profile: null })),
    listOrders: vi.fn(async (skip: number) => (skip === 0
      ? ok({ items: firstPage, hasMore: true })
      : ok({ items: [order(5), order(4)], hasMore: false }))),
    getOrderPayment: vi.fn(async () => ok({ payment: pendingPix })),
    downloadBoleto: vi.fn(async () => new Blob()),
    cancelOrder: vi.fn(async () => ok({})),
  });
});

const CheckoutProbe = () => {
  const location = useLocation();
  return <p data-testid="checkout-page">{`${location.pathname}${location.search}`}</p>;
};

const renderPage = (url: string = '/account/plan') =>
  render(
    <MemoryRouter initialEntries={[url]}>
      <ConfirmProvider>
        <Routes>
          <Route path="/account/plan" element={<AccountPlanPage />} />
          <Route path="/account/plan/checkout" element={<CheckoutProbe />} />
        </Routes>
      </ConfirmProvider>
    </MemoryRouter>,
  );

const settle = async () => {
  await screen.findByRole('heading', { name: 'Seu plano: Business' });
  await waitFor(() => expect(billing.listOrders).toHaveBeenCalled());
  await screen.findAllByText('Contratação do Business');
};

describe('AccountPlanPage — plan, usage and billing', () => {
  it('shows the plan, the badge, the renewal timeline and the usage tiles (unlimited, at the limit)', async () => {
    renderPage();
    await settle();

    expect(screen.getByText('Ativo')).toBeInTheDocument();
    const timeline = screen.getByTestId('plan-timeline');
    expect(within(timeline).getByText('Renova em 08/01/2027')).toBeInTheDocument();
    expect(within(timeline).getByText(/R\$ 99,90 no cartão Visa •••• 4242\./)).toBeInTheDocument();

    const campaigns = screen.getByTestId('usage-campaigns');
    expect(campaigns).toHaveAttribute('data-state', 'unlimited');
    expect(within(campaigns).getByText('12')).toBeInTheDocument();
    expect(within(campaigns).getByText('ilimitado')).toBeInTheDocument();
    expect(within(campaigns).getByText('Sem limite no seu plano')).toBeInTheDocument();

    const brands = screen.getByTestId('usage-brands');
    expect(brands).toHaveAttribute('data-state', 'at-limit');
    expect(within(brands).getByText('de 10')).toBeInTheDocument();
    expect(within(brands).getByText('No limite')).toBeInTheDocument();
    expect(within(brands).getByRole('progressbar')).toHaveAttribute('aria-valuetext', '10 de 10, no limite');
    // Some item at the limit: "Aumentar limites" opens the plan change.
    fireEvent.click(screen.getByRole('button', { name: 'Aumentar limites' }));
    expect(await screen.findByRole('dialog', { name: 'Trocar de plano' })).toBeInTheDocument();
  });

  it('below 80 %: "Restam N" in muted text, primary bar with the current value, no "Aumentar limites"', async () => {
    billing.subscription = {
      ...business, planKey: 'basic', limits: FALLBACK_PLANS[1].limits, usage: { campaigns: 4, brands: 1, members: 0 },
    };
    renderPage();
    await screen.findByRole('heading', { name: 'Seu plano: Basic' });
    const campaigns = screen.getByTestId('usage-campaigns');
    expect(campaigns).toHaveAttribute('data-state', 'ok');
    expect(within(campaigns).getByText('Restam 6')).toBeInTheDocument();
    expect(within(campaigns).queryByText('No limite')).not.toBeInTheDocument();
    const bar = within(campaigns).getByRole('progressbar');
    expect(bar).toHaveAttribute('aria-valuenow', '4');
    expect(bar).toHaveAttribute('aria-valuetext', '4 de 10');
    expect(bar.firstElementChild).toHaveClass('bg-primary');
    expect(screen.queryByRole('button', { name: 'Aumentar limites' })).not.toBeInTheDocument();
  });

  it('from 80 % to the limit: warning bar and "Resta/Restam N" (text, not only color)', async () => {
    billing.subscription = {
      ...business, planKey: 'basic', limits: FALLBACK_PLANS[1].limits, usage: { campaigns: 8, brands: 2, members: 0 },
    };
    renderPage();
    await screen.findByRole('heading', { name: 'Seu plano: Basic' });

    const campaigns = screen.getByTestId('usage-campaigns');
    expect(campaigns).toHaveAttribute('data-state', 'near-limit');
    expect(within(campaigns).getByText('Restam 2')).toHaveClass('text-warning');
    expect(within(campaigns).getByRole('progressbar').firstElementChild).toHaveClass('bg-warning');

    // 2 of 3 brands = 67 %: still below the warning band, muted "Resta 1".
    const brands = screen.getByTestId('usage-brands');
    expect(brands).toHaveAttribute('data-state', 'ok');
    expect(within(brands).getByText('Resta 1')).not.toHaveClass('text-warning');
    expect(screen.queryByRole('button', { name: 'Aumentar limites' })).not.toBeInTheDocument();
  });

  it('shows the next charge (card) and the saved card with change/remove', async () => {
    renderPage();
    await settle();

    const next = screen.getByTestId('next-charge');
    expect(within(next).getByRole('heading', { name: 'Próxima cobrança' })).toBeInTheDocument();
    expect(within(next).getByText('R$ 99,90')).toBeInTheDocument();
    expect(next).toHaveTextContent('em 08/01/2027');
    expect(within(next).getByText('Visa terminado em 4242')).toBeInTheDocument();
    expect(within(next).getByRole('button', { name: 'Trocar cartão' })).toBeInTheDocument();

    const card = screen.getByTestId('saved-card');
    expect(within(card).getByText('Visa •••• 4242')).toBeInTheDocument();
    expect(within(card).getAllByText('Visa terminado em 4242').length).toBeGreaterThan(0);
    expect(within(card).getByRole('button', { name: 'Trocar Visa terminado em 4242' })).toBeInTheDocument();
    expect(within(card).getByRole('button', { name: 'Remover' })).toBeInTheDocument();
    expect(screen.getByTestId('payer-profile')).toHaveTextContent('Ana Souza · ***.982.247-**');
  });

  it('PIX/boleto subscription: no "Trocar cartão" anywhere, e-mail hint, the saved card can still be removed', async () => {
    billing.subscription = { ...business, paymentMethod: 'pix', card: null };
    renderPage();
    await settle();

    const next = screen.getByTestId('next-charge');
    expect(within(next).getByText('PIX')).toBeInTheDocument();
    expect(within(next).getByText('O PIX também chega por e-mail.')).toBeInTheDocument();
    expect(within(next).queryByRole('button', { name: 'Trocar cartão' })).not.toBeInTheDocument();
    const card = screen.getByTestId('saved-card');
    expect(within(card).queryByRole('button', { name: /^Trocar/ })).not.toBeInTheDocument();
    expect(within(card).getByRole('button', { name: 'Remover' })).toBeInTheDocument();
    expect(within(screen.getByTestId('plan-timeline')).getByText('A cobrança chega por e-mail antes do vencimento.')).toBeInTheDocument();
  });

  it('overdue: danger alert with "Pagar agora", open charge in the card and the timeline deadline', async () => {
    billing.subscription = { ...business, status: 'overdue', overdue: true, pendingOrderId: 30, nextDueDate: '2027-01-08' };
    renderPage();
    await settle();

    const alert = screen.getByRole('alert');
    expect(within(alert).getByText('Pagamento em atraso.')).toBeInTheDocument();
    expect(within(alert).getByRole('button', { name: 'Pagar agora' })).toBeInTheDocument();
    const next = screen.getByTestId('next-charge');
    expect(within(next).getByRole('heading', { name: 'Cobrança em aberto' })).toBeInTheDocument();
    expect(within(next).getByText('Venceu em 08/01/2027')).toBeInTheDocument();
    expect(next).toHaveTextContent('Pague até 08/01/2027');
    expect(within(screen.getByTestId('plan-timeline')).getByText('Pague até 08/01/2027')).toBeInTheDocument();
  });

  it('while loading: a skeleton with the same grid of the final layout', () => {
    billing.subscription = null;
    billing.subscriptionState = 'loading';
    const { container } = renderPage();
    const group = container.querySelector('[aria-busy="true"]');
    expect(group).not.toBeNull();
    expect(group).toHaveClass('lg:grid-cols-12');
    expect(group?.querySelectorAll('.lg\\:col-span-7')).toHaveLength(2);
    expect(group?.querySelectorAll('.lg\\:col-span-5')).toHaveLength(2);
    expect(group?.querySelectorAll('.lg\\:col-span-12')).toHaveLength(1);
  });

  it('removing the card asks for confirmation and calls removeSavedCard only after confirming', async () => {
    renderPage();
    await settle();
    const card = screen.getByTestId('saved-card');

    fireEvent.click(within(card).getByRole('button', { name: 'Remover' }));
    let dialog = await screen.findByRole('alertdialog');
    expect(within(dialog).getByText('Remover o cartão salvo?')).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancelar' }));
    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(billing.removeSavedCard).not.toHaveBeenCalled();

    fireEvent.click(within(card).getByRole('button', { name: 'Remover' }));
    dialog = await screen.findByRole('alertdialog');
    await act(async () => {
      fireEvent.click(within(dialog).getByRole('button', { name: 'Remover cartão' }));
    });
    await waitFor(() => expect(billing.removeSavedCard).toHaveBeenCalledTimes(1));
  });
});

describe('AccountPlanPage — change plan', () => {
  const openChangeDialog = async () => {
    fireEvent.click(screen.getByRole('button', { name: 'Trocar de plano' }));
    return screen.findByRole('dialog', { name: 'Trocar de plano' });
  };

  it('opens a dialog with the four plans; the current one is disabled with "Plano atual"', async () => {
    renderPage();
    await settle();
    const dialog = await openChangeDialog();

    expect(within(dialog).getByText('Você está no Business (R$ 99,90/mês).')).toBeInTheDocument();
    expect(within(dialog).getAllByRole('radio')).toHaveLength(4);
    const current = within(dialog).getByRole('radio', { name: /^Business/ });
    expect(current).toBeDisabled();
    expect(within(dialog).getByText('Plano atual')).toBeInTheDocument();
    expect(within(dialog).getByText('Campanhas ilimitadas · 10 marcas · time · MCP')).toBeInTheDocument();
    expect(within(dialog).getByText('10 campanhas · 3 marcas · time')).toBeInTheDocument();
    // Nothing selected yet: only "Fechar" in the footer.
    expect(within(dialog).queryByRole('button', { name: /^Agendar mudança/ })).not.toBeInTheDocument();

    fireEvent.click(within(dialog).getAllByRole('button', { name: 'Fechar' })[0]);
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  });

  it('a lower plan shows the preview and schedules the change', async () => {
    renderPage();
    await settle();
    const dialog = await openChangeDialog();
    fireEvent.click(within(dialog).getByRole('radio', { name: /^Basic/ }));

    await waitFor(() => expect(billing.previewPlan).toHaveBeenCalledWith('basic'));
    const previewBlock = await within(dialog).findByTestId('change-preview');
    expect(within(previewBlock).getByText(/Sem cobrança agora/)).toBeInTheDocument();
    await act(async () => {
      fireEvent.click(within(dialog).getByRole('button', { name: 'Agendar mudança para o Basic' }));
    });
    expect(billing.changePlan).toHaveBeenCalledWith('basic');
  });

  it('a higher plan shows the itemized preview and goes to the checkout of that plan', async () => {
    renderPage();
    await settle();
    const dialog = await openChangeDialog();
    fireEvent.click(within(dialog).getByRole('radio', { name: /^Enterprise/ }));

    const previewBlock = await within(dialog).findByTestId('change-preview');
    expect(within(previewBlock).getByText('Enterprise (mensal)')).toBeInTheDocument();
    expect(within(previewBlock).getByText('Crédito de 18 dias do Business')).toBeInTheDocument();
    expect(within(previewBlock).getByText('−R$ 59,94')).toBeInTheDocument();
    expect(within(previewBlock).getByText('Total hoje')).toBeInTheDocument();
    expect(within(previewBlock).getByText('R$ 139,96')).toBeInTheDocument();
    expect(within(previewBlock).getByText('Depois, R$ 199,90 todo mês a partir de 08/01/2027.')).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Continuar para o pagamento' }));
    expect(await screen.findByTestId('checkout-page')).toHaveTextContent('/account/plan/checkout?plan=enterprise');
    expect(billing.changePlan).not.toHaveBeenCalled();
  });

  it('?change=basic opens the plan change dialog with Basic preselected', async () => {
    renderPage('/account/plan?change=basic');
    const dialog = await screen.findByRole('dialog', { name: 'Trocar de plano' });
    expect(within(dialog).getByRole('radio', { name: /^Basic/ })).toBeChecked();
    await waitFor(() => expect(billing.previewPlan).toHaveBeenCalledWith('basic'));
  });
});

describe('AccountPlanPage — Free plan', () => {
  const free: SubscriptionInfo = {
    planKey: 'free', planRenewsAt: null, status: 'none', billingCycle: null, nextDueDate: null, nextChargeAmount: null,
    paymentMethod: null, card: null, scheduledPlanKey: null, cancelAtPeriodEnd: false, overdue: false, pendingOrderId: null,
    usage: { campaigns: 1, brands: 1, members: 0 },
    limits: FALLBACK_PLANS[0].limits,
  };

  beforeEach(() => {
    billing.subscription = { ...free };
    billing.getSavedCard = vi.fn(async () => ok({ card: null }));
    billing.getProfile = vi.fn(async () => ok({ profile: null }));
    billing.listOrders = vi.fn(async () => ok({ items: [], hasMore: false }));
  });

  it('shows the plan features instead of a timeline, the upgrade card and no cancel section', async () => {
    renderPage();
    await screen.findByRole('heading', { name: 'Seu plano: Gratuito' });

    expect(screen.queryByTestId('plan-timeline')).not.toBeInTheDocument();
    expect(screen.getByRole('list', { name: 'Incluído no Gratuito' })).toBeInTheDocument();
    expect(screen.queryByTestId('next-charge')).not.toBeInTheDocument();
    const upgrade = screen.getByTestId('upgrade-card');
    expect(within(upgrade).getByRole('heading', { name: 'Precisa de mais espaço?' })).toBeInTheDocument();
    expect(within(upgrade).getByText(/No Basic, por R\$ 49,90\/mês:/)).toBeInTheDocument();
    expect(within(upgrade).getByText('Time ilimitado')).toBeInTheDocument();
    expect(within(upgrade).getByRole('link', { name: 'Assinar o Basic' })).toHaveAttribute('href', '/account/plan/checkout?plan=basic');
    expect(screen.queryByRole('button', { name: 'Cancelar assinatura' })).not.toBeInTheDocument();
    expect(within(screen.getByTestId('saved-card')).getByText('Nenhum cartão. Você pode salvar um ao assinar.')).toBeInTheDocument();
  });

  it('"Fazer upgrade" opens the plan change dialog; a "not included" tile preselects the plan that includes it', async () => {
    renderPage();
    await screen.findByRole('heading', { name: 'Seu plano: Gratuito' });

    fireEvent.click(screen.getByRole('button', { name: 'Fazer upgrade' }));
    let dialog = await screen.findByRole('dialog', { name: 'Trocar de plano' });
    expect(within(dialog).getByRole('radio', { name: /^Gratuito/ })).toBeDisabled();
    fireEvent.click(within(dialog).getAllByRole('button', { name: 'Fechar' })[0]);
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());

    const members = screen.getByTestId('usage-members');
    expect(members).toHaveAttribute('data-state', 'not-included');
    expect(within(members).getByText('—')).toBeInTheDocument();
    fireEvent.click(within(members).getByRole('button', { name: 'Disponível a partir do Basic' }));
    dialog = await screen.findByRole('dialog', { name: 'Trocar de plano' });
    expect(within(dialog).getByRole('radio', { name: /^Basic/ })).toBeChecked();
  });

  it('empty history: title and explanation in the table and in the phone list', async () => {
    renderPage();
    await screen.findByRole('heading', { name: 'Seu plano: Gratuito' });
    await waitFor(() => expect(billing.listOrders).toHaveBeenCalled());

    expect((await screen.findAllByText('Nenhum pagamento ainda')).length).toBeGreaterThan(0);
    expect(screen.getAllByText(/cada cobrança aparece aqui/).length).toBeGreaterThan(0);
    expect(screen.queryByTestId('order-list')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Carregar mais' })).not.toBeInTheDocument();
  });
});

describe('AccountPlanPage — cancel and status alerts', () => {
  it('cancel asks for confirmation; dismissing it does not cancel, confirming does', async () => {
    renderPage();
    await settle();

    fireEvent.click(screen.getByRole('button', { name: 'Cancelar assinatura' }));
    let dialog = await screen.findByRole('alertdialog');
    expect(within(dialog).getByText('Cancelar a assinatura?')).toBeInTheDocument();
    expect(within(dialog).getByText(/Você continua no Business até 08\/01\/2027/)).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Manter plano' }));
    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument());
    expect(billing.cancelSubscription).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole('button', { name: 'Cancelar assinatura' }));
    dialog = await screen.findByRole('alertdialog');
    await act(async () => {
      fireEvent.click(within(dialog).getByRole('button', { name: 'Cancelar assinatura' }));
    });
    await waitFor(() => expect(billing.cancelSubscription).toHaveBeenCalledTimes(1));
  });

  it('cancelAtPeriodEnd: the timeline says it, no next charge, "Manter assinatura" sends the current plan', async () => {
    billing.subscription = { ...business, cancelAtPeriodEnd: true };
    renderPage();
    await settle();

    const timeline = screen.getByTestId('plan-timeline');
    expect(within(timeline).getByText('Volta ao Gratuito em 08/01/2027')).toBeInTheDocument();
    expect(within(timeline).getByText(/Nada é apagado/)).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    const next = screen.getByTestId('next-charge');
    expect(within(next).getByText('Nenhuma')).toBeInTheDocument();
    expect(within(next).getByText('O Business vale até 08/01/2027. Não há mais cobranças.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Cancelar assinatura' })).not.toBeInTheDocument();
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Manter assinatura' }));
    });
    expect(billing.changePlan).toHaveBeenCalledWith('business');
  });

  it('scheduledPlanKey: the timeline says it, "Desfazer troca" sends the current plan', async () => {
    billing.subscription = { ...business, scheduledPlanKey: 'basic', nextChargeAmount: 49.9 };
    renderPage();
    await settle();

    const timeline = screen.getByTestId('plan-timeline');
    expect(within(timeline).getByText('Muda para o Basic em 08/01/2027.')).toBeInTheDocument();
    expect(within(timeline).getByText('Até lá você continua no Business, com tudo liberado.')).toBeInTheDocument();
    expect(within(screen.getByTestId('next-charge')).getByText('Primeira cobrança do Basic.')).toBeInTheDocument();
    await act(async () => {
      fireEvent.click(within(timeline).getByRole('button', { name: 'Desfazer troca' }));
    });
    expect(billing.changePlan).toHaveBeenCalledWith('business');
  });
});

const billingError = (status: number, code: string, details: Partial<BillingErrorDetails> = {}) =>
  new BillingApiError(
    new ApiError(status, 'Mensagem da API', null, code),
    { payment: null, pendingOrderId: null, requiresPayment: false, planKey: null, ...details },
  );

const fillChangeCard = () => {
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
};

describe('AccountPlanPage — billing contract', () => {
  it('Free goes through PUT plan (cancel at the end of the period), never DELETE nor the checkout', async () => {
    renderPage();
    await settle();
    fireEvent.click(screen.getByRole('button', { name: 'Trocar de plano' }));
    const dialog = await screen.findByRole('dialog', { name: 'Trocar de plano' });
    fireEvent.click(within(dialog).getByRole('radio', { name: /^Gratuito/ }));

    await within(dialog).findByTestId('change-preview');
    await act(async () => {
      fireEvent.click(within(dialog).getByRole('button', { name: /^Agendar mudança para o/ }));
    });
    expect(billing.changePlan).toHaveBeenCalledWith('free');
    expect(billing.cancelSubscription).not.toHaveBeenCalled();
    expect(screen.queryByTestId('checkout-page')).not.toBeInTheDocument();
  });

  it('402 payment_required on PUT plan goes to the checkout of the planKey of the answer', async () => {
    billing.changePlan = vi.fn(async () => { throw billingError(402, 'payment_required', { requiresPayment: true, planKey: 'enterprise' }); });
    renderPage();
    await settle();
    fireEvent.click(screen.getByRole('button', { name: 'Trocar de plano' }));
    const dialog = await screen.findByRole('dialog', { name: 'Trocar de plano' });
    fireEvent.click(within(dialog).getByRole('radio', { name: /^Basic/ }));

    await within(dialog).findByTestId('change-preview');
    await act(async () => {
      fireEvent.click(within(dialog).getByRole('button', { name: 'Agendar mudança para o Basic' }));
    });
    expect(await screen.findByTestId('checkout-page')).toHaveTextContent('/account/plan/checkout?plan=enterprise');
  });

  it('429 on "Manter assinatura" shows the friendly message', async () => {
    billing.subscription = { ...business, cancelAtPeriodEnd: true };
    billing.changePlan = vi.fn(async () => { throw new ApiError(429, ''); });
    renderPage();
    await settle();

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Manter assinatura' }));
    });
    expect(toast.error).toHaveBeenCalledWith('Aguarde um minuto e tente de novo.');
  });

  it('change card: sends saveCard; cardSaved false shows cardSavedMessage and keeps the saved card', async () => {
    billing.updateSubscriptionCard = vi.fn(async () => ok({
      card: { brand: 'MASTERCARD', last4: '4444', createdAt: '2026-12-13T10:00:00' },
      cardSaved: false,
      cardSavedMessage: 'Não foi possível salvar o cartão agora; ele vale só para esta assinatura.',
    }));
    renderPage();
    await settle();
    const loads = (billing.loadSubscription as ReturnType<typeof vi.fn>).mock.calls.length;

    // The next charge card and the payment card open the same "Trocar cartão" dialog.
    fireEvent.click(within(screen.getByTestId('next-charge')).getByRole('button', { name: 'Trocar cartão' }));
    const dialog = await screen.findByRole('dialog', { name: 'Trocar cartão' });
    fireEvent.click(within(dialog).getByRole('checkbox', { name: /Salvar este cartão/ }));
    fillChangeCard();
    await act(async () => {
      fireEvent.click(within(dialog).getByRole('button', { name: 'Salvar cartão' }));
    });

    expect(billing.updateSubscriptionCard).toHaveBeenCalledWith(
      expect.objectContaining({ number: '4111111111111111' }),
      expect.objectContaining({ cpfCnpj: '52998224725' }),
      true,
    );
    expect(toast.success).toHaveBeenCalledWith('Cartão trocado.');
    expect(toast.warning).toHaveBeenCalledWith('Não foi possível salvar o cartão agora; ele vale só para esta assinatura.');
    expect(within(screen.getByTestId('saved-card')).getByText('Visa •••• 4242')).toBeInTheDocument();
    expect((billing.loadSubscription as ReturnType<typeof vi.fn>).mock.calls.length).toBeGreaterThan(loads);
  });
});

describe('AccountPlanPage — payment history', () => {
  it('renders the rows, loads more with skip = loaded count and opens a pending PIX', async () => {
    renderPage();
    await settle();

    expect(billing.listOrders).toHaveBeenCalledWith(0, 10);
    expect(screen.getAllByText('Renovação do Business').length).toBeGreaterThanOrEqual(9);
    expect(screen.getAllByText('Aguardando pagamento').length).toBeGreaterThan(0);

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Carregar mais' }));
    });
    expect(billing.listOrders).toHaveBeenLastCalledWith(10, 10);
    await waitFor(() => expect(screen.getAllByText('Renovação do Business').length).toBeGreaterThanOrEqual(11));
    expect(screen.queryByRole('button', { name: 'Carregar mais' })).not.toBeInTheDocument();

    // Table (md+) and list (phone) are both in the DOM; CSS shows only one. One pending PIX each.
    const list = screen.getByTestId('order-list');
    expect(within(list).getAllByRole('listitem')).toHaveLength(12);
    const table = screen.getByRole('table');
    expect(within(table).getAllByRole('button', { name: 'Ver pagamento' })).toHaveLength(1);
    const viewButtons = within(list).getAllByRole('button', { name: 'Ver pagamento' });
    expect(viewButtons).toHaveLength(1);
    await act(async () => {
      fireEvent.click(viewButtons[0]);
    });
    expect(billing.getOrderPayment).toHaveBeenCalledWith(30);
    const dialog = await screen.findByRole('dialog');
    expect(await within(dialog).findByRole('img', { name: /QR Code do PIX/ })).toBeInTheDocument();
    expect(within(dialog).getByLabelText('PIX copia e cola')).toHaveValue('000201pix');
  });

  it('phone list: description × amount, "{data} · {forma}" and the status badge per item', async () => {
    renderPage();
    await settle();

    const items = within(screen.getByTestId('order-list')).getAllByRole('listitem');
    const pending = items[0];
    expect(within(pending).getByText('Contratação do Business')).toBeInTheDocument();
    expect(within(pending).getByText('R$ 99,90')).toBeInTheDocument();
    expect(within(pending).getByText('10/12/2026 · PIX')).toBeInTheDocument();
    expect(within(pending).getByText('Aguardando pagamento')).toBeInTheDocument();
    expect(within(pending).getByRole('button', { name: 'Ver pagamento' })).toHaveClass('w-full');
    expect(within(items[1]).queryByRole('button', { name: 'Ver pagamento' })).not.toBeInTheDocument();
  });
});
