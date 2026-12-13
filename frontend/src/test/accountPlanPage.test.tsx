// T027 (feature 017): `/account/plan` — usage × limits, next charge, saved card (remove with
// confirmation), plan change with preview (downgrade scheduled, upgrade → checkout, `?change=`),
// cancel with confirmation, "Manter"/"Desfazer" and the paged payment history with "Ver pagamento".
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
  await screen.findByRole('heading', { name: 'Business' });
  await waitFor(() => expect(billing.listOrders).toHaveBeenCalled());
  await screen.findAllByText('Contratação do Business');
};

describe('AccountPlanPage — plan, usage and billing', () => {
  it('shows the plan, the badge, the renewal and the usage bars ("X de Y", "No limite", unlimited)', async () => {
    renderPage();
    await settle();

    expect(screen.getByText('Ativo')).toBeInTheDocument();
    expect(screen.getByText(/renova em 08\/01\/2027/)).toBeInTheDocument();
    expect(within(screen.getByTestId('usage-campaigns')).getByText('12 · ilimitado')).toBeInTheDocument();
    const brands = screen.getByTestId('usage-brands');
    expect(within(brands).getByText('10 de 10')).toBeInTheDocument();
    expect(within(brands).getByText('No limite')).toBeInTheDocument();
    expect(within(screen.getByTestId('usage-members')).getByText('4 · ilimitado')).toBeInTheDocument();
  });

  it('below the limit: "X de Y" without the "No limite" badge, bar with the current value', async () => {
    billing.subscription = {
      ...business, planKey: 'basic', limits: FALLBACK_PLANS[1].limits, usage: { campaigns: 4, brands: 1, members: 0 },
    };
    renderPage();
    await screen.findByRole('heading', { name: 'Basic' });
    const campaigns = screen.getByTestId('usage-campaigns');
    expect(within(campaigns).getByText('4 de 10')).toBeInTheDocument();
    expect(within(campaigns).queryByText('No limite')).not.toBeInTheDocument();
    expect(within(campaigns).getByRole('progressbar')).toHaveAttribute('aria-valuenow', '4');
  });

  it('shows the next charge and the saved card with change/remove', async () => {
    renderPage();
    await settle();

    expect(screen.getByText('R$ 99,90 em 08/01/2027')).toBeInTheDocument();
    const card = screen.getByTestId('saved-card');
    expect(within(card).getByText('Visa •••• 4242')).toBeInTheDocument();
    expect(within(card).getByText('Visa terminado em 4242')).toBeInTheDocument();
    expect(within(card).getByRole('button', { name: 'Trocar cartão' })).toBeInTheDocument();
    expect(within(card).getByRole('button', { name: 'Remover' })).toBeInTheDocument();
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
  it('a lower plan shows the preview and schedules the change', async () => {
    renderPage();
    await settle();
    fireEvent.click(screen.getByRole('button', { name: 'Trocar de plano' }));
    fireEvent.click(await screen.findByRole('radio', { name: /^Basic/ }));

    await waitFor(() => expect(billing.previewPlan).toHaveBeenCalledWith('basic'));
    const previewBlock = await screen.findByTestId('change-preview');
    expect(within(previewBlock).getByText(/Sem cobrança agora/)).toBeInTheDocument();
    await act(async () => {
      fireEvent.click(within(previewBlock).getByRole('button', { name: 'Agendar mudança para o Basic' }));
    });
    expect(billing.changePlan).toHaveBeenCalledWith('basic');
  });

  it('a higher plan goes to the checkout of that plan', async () => {
    renderPage();
    await settle();
    fireEvent.click(screen.getByRole('button', { name: 'Trocar de plano' }));
    fireEvent.click(await screen.findByRole('radio', { name: /^Enterprise/ }));

    const previewBlock = await screen.findByTestId('change-preview');
    expect(within(previewBlock).getByText(/R\$ 139,96/)).toBeInTheDocument();
    fireEvent.click(within(previewBlock).getByRole('button', { name: 'Continuar para o pagamento' }));
    expect(await screen.findByTestId('checkout-page')).toHaveTextContent('/account/plan/checkout?plan=enterprise');
    expect(billing.changePlan).not.toHaveBeenCalled();
  });

  it('?change=basic opens the plan change with Basic preselected', async () => {
    renderPage('/account/plan?change=basic');
    expect(await screen.findByRole('radio', { name: /^Basic/ })).toBeChecked();
    await waitFor(() => expect(billing.previewPlan).toHaveBeenCalledWith('basic'));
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

  it('cancelAtPeriodEnd: "Manter assinatura" sends the current plan', async () => {
    billing.subscription = { ...business, cancelAtPeriodEnd: true };
    renderPage();
    await settle();

    expect(screen.getByText('Assinatura cancelada.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Cancelar assinatura' })).not.toBeInTheDocument();
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Manter assinatura' }));
    });
    expect(billing.changePlan).toHaveBeenCalledWith('business');
  });

  it('scheduledPlanKey: "Desfazer" sends the current plan', async () => {
    billing.subscription = { ...business, scheduledPlanKey: 'basic' };
    renderPage();
    await settle();

    expect(screen.getByText('Muda para o Basic em 08/01/2027.')).toBeInTheDocument();
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Desfazer' }));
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
    fireEvent.click(await screen.findByRole('radio', { name: /^Gratuito/ }));

    const previewBlock = await screen.findByTestId('change-preview');
    await act(async () => {
      fireEvent.click(within(previewBlock).getByRole('button', { name: /^Agendar mudança para o/ }));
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
    fireEvent.click(await screen.findByRole('radio', { name: /^Basic/ }));

    const previewBlock = await screen.findByTestId('change-preview');
    await act(async () => {
      fireEvent.click(within(previewBlock).getByRole('button', { name: 'Agendar mudança para o Basic' }));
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

    fireEvent.click(within(screen.getByTestId('saved-card')).getByRole('button', { name: 'Trocar cartão' }));
    const dialog = await screen.findByRole('dialog');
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

    const viewButtons = screen.getAllByRole('button', { name: 'Ver pagamento' });
    expect(viewButtons).toHaveLength(1);
    await act(async () => {
      fireEvent.click(viewButtons[0]);
    });
    expect(billing.getOrderPayment).toHaveBeenCalledWith(30);
    const dialog = await screen.findByRole('dialog');
    expect(await within(dialog).findByRole('img', { name: /QR Code do PIX/ })).toBeInTheDocument();
    expect(within(dialog).getByLabelText('PIX copia e cola')).toHaveValue('000201pix');
  });
});
