// Feature 018 (T019/T027): checkout wizard `/account/plan/checkout?plan=&step=&method=&order=` —
// Plano → Pagador → Forma → Pagamento → Conclusão, state in the URL (guard by `resolveStep`),
// PIX/boleto generated only by "Gerar" at the payment step, card data never in URL/storage, the
// order reopened by `?order=` without a new charge, inline "Cancelar cobrança" and no dialog at all.
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import CheckoutPage from '../Pages/CheckoutPage';
import { ApiError } from '../Services/apiHelpers';
import {
  FALLBACK_PAYMENTS,
  FALLBACK_PLANS,
  type BillingProfile,
  type PaymentCheckout,
  type PlanPreviewInfo,
  type SubscriptionInfo,
} from '../types/billing';

vi.mock('react-i18next', () => import('./ptI18nMock'));
vi.mock('sonner', () => ({
  toast: Object.assign(vi.fn(), { success: vi.fn(), error: vi.fn(), warning: vi.fn(), info: vi.fn() }),
}));

const authMock = vi.hoisted(() => ({
  user: { userId: 1, name: 'Ana Souza', email: 'ana@exemplo.com' },
}));
vi.mock('../hooks/useAuth', () => ({ useAuth: () => authMock, default: () => authMock }));

const billing = vi.hoisted(() => ({}) as Record<string, unknown>);
vi.mock('../hooks/useBilling', () => ({
  useBilling: () => billing,
  useOptionalBilling: () => billing,
  default: () => billing,
}));

const subscription: SubscriptionInfo = {
  planKey: 'basic', planRenewsAt: '2027-01-08T00:00:00', status: 'active', billingCycle: 'monthly',
  nextDueDate: '2027-01-08', nextChargeAmount: 49.9, paymentMethod: 'pix', card: null,
  scheduledPlanKey: null, cancelAtPeriodEnd: false, overdue: false, pendingOrderId: null, nextChargeOrderId: null,
  usage: { campaigns: 2, brands: 1, members: 0 },
  limits: FALLBACK_PLANS[1].limits,
};

const preview: PlanPreviewInfo = {
  changeKind: 'upgrade', listAmount: 99.9, prorationCredit: 25.5, prorationDays: 16, totalAmount: 74.4,
  minimumApplied: false, effectiveAt: null, nextChargeAmount: 99.9, nextChargeDate: '2027-01-08',
};

const profile: BillingProfile = { name: 'Ana Souza', cpfCnpj: '***.982.247-**' };

const checkout = (overrides: Partial<PaymentCheckout> = {}): PaymentCheckout => ({
  orderId: 77, kind: 'upgrade', upcoming: false, canCancel: true, status: 'paid', method: 'credit_card', amount: 74.4, listAmount: 99.9, prorationCredit: 25.5,
  dueDate: '2026-12-13', pix: null, boleto: null, card: null, message: null, cardSaved: null, cardSavedMessage: null,
  ...overrides,
} as PaymentCheckout);

const PIX = {
  qrCodeImage: 'iVBORw0KGgo=', copyPaste: '000201pix', expiresAt: '2026-12-14T10:00:00',
};

const ok = <T extends object>(data: T): T & { sucesso: boolean; mensagem: null; erros: null } =>
  ({ sucesso: true, mensagem: null, erros: null, ...data });

beforeEach(() => {
  Object.assign(billing, {
    plans: [...FALLBACK_PLANS],
    payments: { ...FALLBACK_PAYMENTS },
    loadPlans: vi.fn(async () => undefined),
    subscription,
    subscriptionState: 'ready',
    currentPlanKey: 'basic',
    loadSubscription: vi.fn(async () => undefined),
    previewPlan: vi.fn(async () => ok({ preview })),
    getProfile: vi.fn(async () => ok({ profile })),
    updateProfile: vi.fn(async (next: BillingProfile) => ok({ profile: { name: next.name, cpfCnpj: '***.982.247-**' } })),
    getSavedCard: vi.fn(async () => ok({ card: null })),
    cancelOrder: vi.fn(async () => ok({})),
    subscribe: vi.fn(async () => ok({ payment: checkout() })),
    getOrderPayment: vi.fn(async () => ok({ payment: checkout({ orderId: 55, status: 'pending', method: 'pix', pix: PIX }) })),
    listOrders: vi.fn(async () => ok({
      items: [{ orderId: 55, kind: 'upgrade', planKey: 'business', amount: 74.4, paymentMethod: 'pix', status: 'pending', createdAt: '2026-12-13T10:00:00', paidAt: null }],
      total: 1, skip: 0, take: 50,
    })),
    downloadBoleto: vi.fn(async () => new Blob(['%PDF'], { type: 'application/pdf' })),
  });
});

afterEach(() => {
  localStorage.clear();
  sessionStorage.clear();
});

const LocationProbe = () => {
  const location = useLocation();
  return <p data-testid="location">{`${location.pathname}${location.search}`}</p>;
};

const renderCheckout = (search: string) =>
  render(
    <MemoryRouter initialEntries={[`/account/plan/checkout${search}`]}>
      <Routes>
        <Route path="/account/plan/checkout" element={<><CheckoutPage /><LocationProbe /></>} />
        <Route path="*" element={<LocationProbe />} />
      </Routes>
    </MemoryRouter>,
  );

const location = () => screen.getByTestId('location').textContent ?? '';
const expectLocation = async (pattern: RegExp) => waitFor(() => expect(location()).toMatch(pattern));
const noDialog = () => {
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
};

const input = (id: string): HTMLInputElement => {
  const element = document.getElementById(id);
  if (!element) throw new Error(`#${id} not found`);
  return element as HTMLInputElement;
};

const fillCard = () => {
  fireEvent.change(input('checkout-card-number'), { target: { value: '4111111111111111' } });
  fireEvent.change(input('checkout-card-holderName'), { target: { value: 'ana souza' } });
  fireEvent.change(input('checkout-card-expiry'), { target: { value: '12/30' } });
  fireEvent.change(input('checkout-card-ccv'), { target: { value: '123' } });
  fireEvent.change(input('checkout-card-ownerCpfCnpj'), { target: { value: '52998224725' } });
  fireEvent.change(input('checkout-card-postalCode'), { target: { value: '01001000' } });
  fireEvent.change(input('checkout-card-addressNumber'), { target: { value: '10' } });
  fireEvent.change(input('checkout-card-phone'), { target: { value: '11999998888' } });
};

describe('CheckoutPage — wizard navigation', () => {
  it('starts at "plan" with the summary; Continuar moves to the payer step in the URL', async () => {
    renderCheckout('?plan=business');
    expect(await screen.findByRole('heading', { name: 'Confira seu plano' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1, name: 'Assinar o Business' })).toBeInTheDocument();
    expect(billing.previewPlan).toHaveBeenCalledWith('business');
    expect(screen.getByRole('navigation', { name: 'Etapas do pagamento' })).toBeInTheDocument();
    // The guard first writes `step=plan` with replace; click only after that landed.
    await expectLocation(/step=plan/);

    fireEvent.click(screen.getByRole('button', { name: 'Continuar' }));
    await expectLocation(/step=payer/);
    expect(await screen.findByRole('heading', { name: 'Quem está pagando' })).toBeInTheDocument();
    expect(billing.subscribe).not.toHaveBeenCalled();
    noDialog();
  });

  it('no plan → plan change page; a downgrade → confirmation of the plan change page', async () => {
    renderCheckout('');
    await expectLocation(/^\/account\/plan\/change$/);
  });

  it('a downgrade goes to the confirmation of the plan change page', async () => {
    billing.currentPlanKey = 'enterprise';
    billing.previewPlan = vi.fn(async () => ok({ preview: { ...preview, changeKind: 'downgrade' } }));
    renderCheckout('?plan=business');
    await expectLocation(/^\/account\/plan\/change\?plan=business&step=confirm$/);
  });

  it('guard: "payment" without a method is corrected to "method" (replace)', async () => {
    renderCheckout('?plan=business&step=payment');
    expect(await screen.findByRole('heading', { name: 'Como você quer pagar' })).toBeInTheDocument();
    await expectLocation(/step=method/);
  });

  it('guard: without payer data, "method" is corrected to "payer"', async () => {
    billing.getProfile = vi.fn(async () => ok({ profile: null }));
    renderCheckout('?plan=business&step=method');
    expect(await screen.findByRole('heading', { name: 'Quem está pagando' })).toBeInTheDocument();
    await expectLocation(/step=payer/);
  });

  it('payer form saves the profile and moves to the method step', async () => {
    billing.getProfile = vi.fn(async () => ok({ profile: null }));
    renderCheckout('?plan=business&step=payer');
    await screen.findByRole('heading', { name: 'Quem está pagando' });
    fireEvent.change(input('checkout-payer-document'), { target: { value: '52998224725' } });
    await act(async () => {
      fireEvent.click(screen.getAllByRole('button', { name: 'Continuar' })[0]);
    });
    await waitFor(() => expect(billing.updateProfile).toHaveBeenCalledWith({ name: 'Ana Souza', cpfCnpj: '52998224725' }));
    await expectLocation(/step=method/);
  });

  it('method step requires a choice and charges nothing', async () => {
    renderCheckout('?plan=business&step=method');
    await screen.findByRole('heading', { name: 'Como você quer pagar' });
    fireEvent.click(screen.getByRole('button', { name: 'Continuar' }));
    expect(await screen.findByText('Escolha uma forma de pagamento.')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('radio', { name: /^PIX/ }));
    fireEvent.click(screen.getByRole('button', { name: 'Continuar' }));
    await expectLocation(/step=payment&method=pix|method=pix.*step=payment|step=payment.*method=pix/);
    expect(billing.subscribe).not.toHaveBeenCalled();
  });
});

describe('CheckoutPage — payment step', () => {
  it('PIX is generated only by "Gerar PIX"; the order goes to the URL and the QR shows', async () => {
    billing.subscribe = vi.fn(async () => ok({ payment: checkout({ status: 'pending', method: 'pix', pix: PIX }) }));
    renderCheckout('?plan=business&step=payment&method=pix');
    await screen.findByRole('heading', { name: 'Pagamento' });
    expect(billing.subscribe).not.toHaveBeenCalled();

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Gerar PIX' }));
    });
    expect(billing.subscribe).toHaveBeenCalledWith('business', { method: 'pix' });
    await expectLocation(/order=77/);
    expect(await screen.findByLabelText('PIX copia e cola')).toHaveValue('000201pix');
    // No "Voltar" once the charge exists.
    expect(screen.queryByRole('button', { name: 'Voltar' })).not.toBeInTheDocument();
    noDialog();
  });

  it('card: pays, goes to "done" and never puts card data in the URL or storage', async () => {
    renderCheckout('?plan=business&step=payment&method=credit_card');
    await screen.findByRole('heading', { name: 'Pagamento' });
    fillCard();
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: /^Pagar R\$/ }));
    });
    expect(billing.subscribe).toHaveBeenCalledWith('business', expect.objectContaining({ method: 'credit_card' }));
    expect(await screen.findByRole('heading', { name: 'Pagamento confirmado' })).toBeInTheDocument();
    expect(screen.getByText('Sua conta agora está no Business.')).toBeInTheDocument();
    await expectLocation(/step=done/);
    expect(location()).not.toContain('4111');
    expect(JSON.stringify({ ...localStorage })).not.toContain('4111');
    expect(JSON.stringify({ ...sessionStorage })).not.toContain('4111');
  });

  it('refused card stays on the payment step with the reason', async () => {
    billing.subscribe = vi.fn(async () => { throw new ApiError(402, 'Confira os dados ou use outro cartão.', null, 'payment_refused'); });
    renderCheckout('?plan=business&step=payment&method=credit_card');
    await screen.findByRole('heading', { name: 'Pagamento' });
    fillCard();
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: /^Pagar R\$/ }));
    });
    expect(await screen.findByText('Pagamento recusado.')).toBeInTheDocument();
    expect(location()).toMatch(/step=payment/);
  });

  it('?order=55 without plan reopens the pending PIX without a new charge', async () => {
    renderCheckout('?order=55');
    expect(await screen.findByLabelText('PIX copia e cola')).toHaveValue('000201pix');
    expect(billing.getOrderPayment).toHaveBeenCalledWith(55);
    expect(billing.subscribe).not.toHaveBeenCalled();
    await expectLocation(/plan=business/);
    expect(location()).toMatch(/step=payment/);
  });

  it('a paid order opens "done"', async () => {
    billing.getOrderPayment = vi.fn(async () => ok({ payment: checkout({ orderId: 55, status: 'paid' }) }));
    renderCheckout('?plan=business&step=payment&order=55');
    expect(await screen.findByRole('heading', { name: 'Pagamento confirmado' })).toBeInTheDocument();
    await expectLocation(/step=done/);
  });

  it('"Cancelar cobrança" asks inline (no dialog) and goes back to the method step', async () => {
    renderCheckout('?plan=business&step=payment&method=pix&order=55');
    await screen.findByLabelText('PIX copia e cola');
    fireEvent.click(screen.getByRole('button', { name: 'Cancelar este pagamento' }));
    expect(await screen.findByText('Cancelar esta cobrança?')).toBeInTheDocument();
    noDialog();
    expect(billing.cancelOrder).not.toHaveBeenCalled();
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Cancelar cobrança' }));
    });
    expect(billing.cancelOrder).toHaveBeenCalledWith(55);
    await expectLocation(/step=method/);
    expect(location()).not.toMatch(/order=/);
  });

  // Feature 019: a renewal cannot be canceled alone (the server refuses), only the subscription.
  it('renewal order: no "Cancelar cobrança", link "Cancelar assinatura" → /account/plan/cancel', async () => {
    billing.getOrderPayment = vi.fn(async () => ok({
      payment: checkout({
        orderId: 56, kind: 'renewal', upcoming: true, canCancel: false, status: 'pending', method: 'pix', pix: PIX, dueDate: '2099-01-08',
      }),
    }));
    billing.listOrders = vi.fn(async () => ok({
      items: [{
        orderId: 56, kind: 'renewal', planKey: 'basic', amount: 49.9, paymentMethod: 'pix', status: 'pending',
        createdAt: '2026-12-13T10:00:00', paidAt: null, dueDate: '2027-01-08', upcoming: true, canCancel: false,
      }],
      total: 1, skip: 0, take: 50,
    }));
    renderCheckout('?order=56');
    expect(await screen.findByLabelText('PIX copia e cola')).toHaveValue('000201pix');
    expect(screen.queryByRole('button', { name: 'Cancelar este pagamento' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Cancelar cobrança' })).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Cancelar assinatura' })).toHaveAttribute('href', '/account/plan/cancel');
    // Not due yet: a calm "vence em" note, never the "Aguardando a confirmação…" spinner.
    expect(screen.getByTestId('renewal-due-note')).toHaveTextContent('Sua mensalidade vence em 08/01/2099.');
    expect(screen.queryByText(/Aguardando a confirmação/)).not.toBeInTheDocument();
    expect(billing.cancelOrder).not.toHaveBeenCalled();
    expect(billing.subscribe).not.toHaveBeenCalled();
    noDialog();
  });

  it('server refusing the cancel shows the error toast and keeps the charge', async () => {
    const { toast } = await import('sonner');
    billing.cancelOrder = vi.fn(async () => { throw new ApiError(409, 'Esta cobrança não pode ser cancelada.', null, 'cancel_renewal'); });
    renderCheckout('?plan=business&step=payment&method=pix&order=55');
    await screen.findByLabelText('PIX copia e cola');
    fireEvent.click(screen.getByRole('button', { name: 'Cancelar este pagamento' }));
    await act(async () => {
      fireEvent.click(await screen.findByRole('button', { name: 'Cancelar cobrança' }));
    });
    expect(billing.cancelOrder).toHaveBeenCalledWith(55);
    await waitFor(() => expect(toast.error).toHaveBeenCalled());
    expect(location()).toMatch(/order=55/);
  });
});
