// T023/T027 (feature 017): checkout `/account/plan/checkout?plan=` — summary from the preview,
// redirects, payer data with CPF/CNPJ check digits, card form (cleared after every submit, never in
// storage/URL/console), saved card, PIX with polling (3 s, up to 30 min), boleto and refusals.
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import CheckoutPage from '../Pages/CheckoutPage';
import { ApiError } from '../Services/apiHelpers';
import { BillingApiError } from '../Services/billingService';
import {
  FALLBACK_PAYMENTS,
  FALLBACK_PLANS,
  type BillingErrorDetails,
  type BillingProfile,
  type PaymentCheckout,
  type PlanPreviewInfo,
  type SavedCardInfo,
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

const subscription: SubscriptionInfo = {
  planKey: 'basic', planRenewsAt: '2027-01-08T00:00:00', status: 'active', billingCycle: 'monthly',
  nextDueDate: '2027-01-08', nextChargeAmount: 49.9, paymentMethod: 'pix', card: null,
  scheduledPlanKey: null, cancelAtPeriodEnd: false, overdue: false, pendingOrderId: null,
  usage: { campaigns: 2, brands: 1, members: 0 },
  limits: FALLBACK_PLANS[1].limits,
};

const preview: PlanPreviewInfo = {
  changeKind: 'upgrade', listAmount: 99.9, prorationCredit: 25.5, prorationDays: 16, totalAmount: 74.4,
  minimumApplied: false, effectiveAt: null, nextChargeAmount: 99.9, nextChargeDate: '2027-01-08',
};

const profile: BillingProfile = { name: 'Ana Souza', cpfCnpj: '***.982.247-**' };
const visa: SavedCardInfo = { brand: 'VISA', last4: '4242', createdAt: '2026-11-01T10:00:00' };

const checkout = (overrides: Partial<PaymentCheckout> = {}): PaymentCheckout => ({
  orderId: 77, status: 'paid', method: 'credit_card', amount: 74.4, listAmount: 99.9, prorationCredit: 25.5,
  dueDate: '2026-12-13', pix: null, boleto: null, card: null, message: null, cardSaved: null, cardSavedMessage: null,
  ...overrides,
} as PaymentCheckout);

const ok = <T extends object>(data: T): T & { sucesso: boolean; mensagem: null; erros: null } =>
  ({ sucesso: true, mensagem: null, erros: null, ...data });

const PIX = {
  qrCodeImage: 'data:image/png;base64,iVBORw0KGgo=',
  copyPaste: '00020126580014br.gov.bcb.pix0136abc',
  expiresAt: '2026-12-14T02:59:00',
};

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
    getOrderPayment: vi.fn(async () => ok({ payment: checkout({ status: 'pending', method: 'pix', pix: PIX }) })),
    downloadBoleto: vi.fn(async () => new Blob(['%PDF'], { type: 'application/pdf' })),
  });
});

afterEach(() => {
  vi.useRealTimers();
  localStorage.clear();
  sessionStorage.clear();
});

const PlanPageProbe = () => {
  const location = useLocation();
  return <p data-testid="plan-page">{`${location.pathname}${location.search}`}</p>;
};

const renderCheckout = (plan: string = 'business') =>
  render(
    <MemoryRouter initialEntries={[`/account/plan/checkout?plan=${plan}`]}>
      <Routes>
        <Route path="/account/plan/checkout" element={<CheckoutPage />} />
        <Route path="/account/plan" element={<PlanPageProbe />} />
      </Routes>
    </MemoryRouter>,
  );

const input = (id: string): HTMLInputElement => {
  const element = document.getElementById(id);
  if (!element) throw new Error(`#${id} not found`);
  return element as HTMLInputElement;
};

const chooseMethod = async (name: RegExp) => {
  fireEvent.click(await screen.findByRole('radio', { name }));
};

/** Fills the card form (payer document not typed in this session → the CPF field is shown). */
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

const submitCard = async () => {
  await act(async () => {
    fireEvent.click(screen.getByRole('button', { name: /^Pagar R\$/ }));
  });
};

describe('CheckoutPage — summary and redirects', () => {
  it('shows the plan price, the proration credit and the total today from GET plan/preview', async () => {
    renderCheckout();
    const summary = await screen.findByTestId('checkout-summary');
    expect(billing.previewPlan).toHaveBeenCalledWith('business');
    expect(within(summary).getByText('Preço do plano')).toBeInTheDocument();
    expect(within(summary).getAllByText(/99,90/).length).toBeGreaterThan(0);
    expect(within(summary).getByText('Crédito proporcional (16 dias)')).toBeInTheDocument();
    expect(within(summary).getByText(/25,50/)).toBeInTheDocument();
    expect(within(summary).getByText('Total hoje')).toBeInTheDocument();
    expect(within(summary).getByText(/74,40/)).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Assinar o Business' })).toBeInTheDocument();
  });

  it.each(['nope', 'free', 'basic'])('plan=%s (invalid, Free or the current plan) → /account/plan', async (plan) => {
    renderCheckout(plan);
    expect(await screen.findByTestId('plan-page')).toHaveTextContent(/^\/account\/plan$/);
  });

  it('a downgrade goes to the plan change of /account/plan', async () => {
    billing.currentPlanKey = 'enterprise';
    billing.previewPlan = vi.fn(async () => ok({ preview: { ...preview, changeKind: 'downgrade' } }));
    renderCheckout();
    expect(await screen.findByTestId('plan-page')).toHaveTextContent('/account/plan?change=business');
  });
});

describe('CheckoutPage — payer step', () => {
  it('validates the CPF/CNPJ check digits before saving the payer', async () => {
    billing.getProfile = vi.fn(async () => ok({ profile: null }));
    const user = userEvent.setup();
    renderCheckout();

    await screen.findByRole('heading', { name: 'Seus dados' });
    await user.type(input('checkout-payer-name'), 'Ana Souza');
    await user.type(input('checkout-payer-document'), '11111111111');
    await user.click(screen.getByRole('button', { name: 'Continuar' }));

    expect(await screen.findByText('Informe um CPF ou CNPJ válido.')).toBeInTheDocument();
    expect(billing.updateProfile).not.toHaveBeenCalled();

    await user.clear(input('checkout-payer-document'));
    await user.type(input('checkout-payer-document'), '52998224725');
    await user.click(screen.getByRole('button', { name: 'Continuar' }));

    await waitFor(() => expect(billing.updateProfile).toHaveBeenCalledWith({ name: 'Ana Souza', cpfCnpj: '52998224725' }));
    expect(await screen.findByRole('radio', { name: /^PIX/ })).toBeInTheDocument();
  });
});

describe('CheckoutPage — credit card', () => {
  it('"Salvar este cartão" starts unchecked; submit sends the card once and shows the success', async () => {
    renderCheckout();
    await chooseMethod(/^Cartão de crédito/);
    expect(screen.getByRole('checkbox', { name: /Salvar este cartão para as próximas compras/ })).not.toBeChecked();
    fillCard();
    await submitCard();

    expect(billing.subscribe).toHaveBeenCalledTimes(1);
    expect(billing.subscribe).toHaveBeenCalledWith('business', {
      method: 'credit_card',
      creditCard: { holderName: 'ANA SOUZA', number: '4111111111111111', expiryMonth: '12', expiryYear: '2030', ccv: '123' },
      creditCardHolder: {
        name: 'Ana Souza', email: 'ana@example.com', cpfCnpj: '52998224725',
        postalCode: '01001000', addressNumber: '10', phone: '11999998888',
      },
      saveCard: false,
    });
    expect(await screen.findByText('Sua conta agora está no Business.')).toBeInTheDocument();
    expect(billing.loadSubscription).toHaveBeenCalled();
    expect(document.getElementById('checkout-card-number')).toBeNull();
    expect(Array.from(document.querySelectorAll('input')).some((el) => el.value.includes('4111'))).toBe(false);
  });

  it('402 payment_refused: shows the refused alert and clears number, expiry and security code', async () => {
    billing.subscribe = vi.fn(async () => {
      throw new ApiError(402, 'Confira os dados ou use outro cartão.', null, 'payment_refused');
    });
    renderCheckout();
    await chooseMethod(/^Cartão de crédito/);
    fireEvent.click(screen.getByRole('checkbox', { name: /Salvar este cartão/ }));
    fillCard();
    await submitCard();

    expect(billing.subscribe).toHaveBeenCalledWith('business', expect.objectContaining({ saveCard: true }));
    expect(await screen.findByText('Pagamento recusado.')).toBeInTheDocument();
    expect(screen.getByText('Confira os dados ou use outro cartão.')).toBeInTheDocument();
    expect(input('checkout-card-number').value).toBe('');
    expect(input('checkout-card-ccv').value).toBe('');
    expect(input('checkout-card-expiry').value).toBe('');
    expect(screen.getByRole('checkbox', { name: /Salvar este cartão/ })).not.toBeChecked();
  });

  it('a refused status in the answer also shows the alert and clears the card', async () => {
    billing.subscribe = vi.fn(async () => ok({ payment: checkout({ status: 'refused', message: null }) }));
    renderCheckout();
    await chooseMethod(/^Cartão de crédito/);
    fillCard();
    await submitCard();

    expect(await screen.findByText('Pagamento recusado.')).toBeInTheDocument();
    expect(input('checkout-card-number').value).toBe('');
    expect(input('checkout-card-ccv').value).toBe('');
  });

  it('never keeps the card in storage, URL or console', async () => {
    const spies = (['log', 'info', 'warn', 'error', 'debug'] as const).map((level) =>
      vi.spyOn(console, level).mockImplementation(() => undefined));
    billing.subscribe = vi.fn(async () => {
      throw new ApiError(402, 'Confira os dados ou use outro cartão.', null, 'payment_refused');
    });
    renderCheckout();
    await chooseMethod(/^Cartão de crédito/);
    fillCard();
    expect(input('checkout-card-number').value).toBe('4111 1111 1111 1111');
    await submitCard();
    await screen.findByText('Pagamento recusado.');

    const stored = (storage: Storage): string[] =>
      Array.from({ length: storage.length }, (_, i) => `${storage.key(i)}=${storage.getItem(storage.key(i) ?? '')}`);
    for (const entry of [...stored(localStorage), ...stored(sessionStorage)]) {
      expect(entry).not.toContain('4111111111111111');
      expect(entry).not.toContain('4111 1111');
      expect(entry).not.toMatch(/ccv|cvv/i);
      expect(entry.split('=')[1]).not.toBe('123');
    }
    expect(window.location.href).not.toContain('4111');
    expect(window.location.href).not.toMatch(/ccv|cvv/i);
    expect(document.cookie).not.toContain('4111');
    for (const spy of spies) {
      for (const call of spy.mock.calls) {
        expect(call.map((arg) => (typeof arg === 'string' ? arg : JSON.stringify(arg) ?? '')).join(' ')).not.toContain('4111111111111111');
      }
    }
    spies.forEach((spy) => spy.mockRestore());
  });
});

describe('CheckoutPage — saved card', () => {
  beforeEach(() => {
    billing.getSavedCard = vi.fn(async () => ok({ card: visa }));
  });

  it('offers "Visa •••• 4242" first and pays with useSavedCard', async () => {
    renderCheckout();
    const tile = await screen.findByRole('radio', { name: /^Visa •••• 4242/ });
    expect(tile).toBeChecked();
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: /^Pagar R\$.*com Visa •••• 4242/ }));
    });
    expect(billing.subscribe).toHaveBeenCalledWith('business', { method: 'credit_card', useSavedCard: true });
    expect(await screen.findByText('Sua conta agora está no Business.')).toBeInTheDocument();
  });

  it('400 saved_card_unavailable switches to the card form with the info alert', async () => {
    billing.subscribe = vi.fn(async () => {
      throw new ApiError(400, 'Cartão indisponível', null, 'saved_card_unavailable');
    });
    renderCheckout();
    await screen.findByRole('radio', { name: /^Visa •••• 4242/ });
    const getSavedCard = billing.getSavedCard as ReturnType<typeof vi.fn>;
    getSavedCard.mockClear();
    getSavedCard.mockImplementation(async () => ok({ card: null }));
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: /com Visa •••• 4242/ }));
    });

    expect(await screen.findByText('O cartão salvo não está mais disponível. Use outro cartão.')).toBeInTheDocument();
    expect(screen.getByText('Cartão salvo indisponível')).toBeInTheDocument();
    expect(document.getElementById('checkout-card-number')).not.toBeNull();
    await waitFor(() => expect(getSavedCard).toHaveBeenCalled());
    await waitFor(() => expect(screen.queryByRole('radio', { name: /^Visa •••• 4242/ })).not.toBeInTheDocument());
  });
});

describe('CheckoutPage — PIX with polling', () => {
  const flush = async (ms: number = 0) => {
    await act(async () => { await vi.advanceTimersByTimeAsync(ms); });
  };

  const generatePix = async () => {
    renderCheckout();
    await flush();
    fireEvent.click(screen.getByRole('radio', { name: /^PIX/ }));
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Gerar PIX' }));
    });
    await flush();
  };

  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'] });
    vi.setSystemTime(new Date(2026, 11, 13, 10, 0, 0));
    billing.subscribe = vi.fn(async () => ok({ payment: checkout({ status: 'pending', method: 'pix', pix: PIX }) }));
  });

  it('shows the QR Code, the copy-paste code and the expiry; polls every 3 s until paid', async () => {
    await generatePix();

    expect(billing.subscribe).toHaveBeenCalledWith('business', { method: 'pix' });
    expect(screen.getByRole('img', { name: /QR Code do PIX de R\$/ })).toHaveAttribute('src', PIX.qrCodeImage);
    expect(screen.getByLabelText('PIX copia e cola')).toHaveValue(PIX.copyPaste);
    expect(screen.getByText(/^Válido até/)).toBeInTheDocument();
    expect(screen.getByText('Aguardando a confirmação do pagamento… Esta página se atualiza sozinha.')).toBeInTheDocument();
    expect(billing.getOrderPayment).not.toHaveBeenCalled();

    await flush(3000);
    expect(billing.getOrderPayment).toHaveBeenCalledTimes(1);
    expect(billing.getOrderPayment).toHaveBeenCalledWith(77);
    await flush(3000);
    expect(billing.getOrderPayment).toHaveBeenCalledTimes(2);

    const getOrderPayment = billing.getOrderPayment as ReturnType<typeof vi.fn>;
    getOrderPayment.mockImplementation(async () => ok({ payment: checkout({ status: 'paid', method: 'pix', pix: PIX }) }));
    await flush(3000);
    expect(getOrderPayment).toHaveBeenCalledTimes(3);
    expect(screen.getByText('Sua conta agora está no Business.')).toBeInTheDocument();
    expect(billing.loadSubscription).toHaveBeenCalled();
    const calls = getOrderPayment.mock.calls.length;
    await flush(30000);
    expect((billing.getOrderPayment as ReturnType<typeof vi.fn>).mock.calls.length).toBe(calls);
  });

  it('stops after 30 minutes with the timeout message', async () => {
    await generatePix();
    await flush(30 * 60 * 1000);
    await flush(3000);

    expect(screen.getByText('Ainda não recebemos a confirmação.')).toBeInTheDocument();
    const calls = (billing.getOrderPayment as ReturnType<typeof vi.fn>).mock.calls.length;
    expect(calls).toBeGreaterThan(500);
    expect(calls).toBeLessThanOrEqual(600);
    await flush(60000);
    expect((billing.getOrderPayment as ReturnType<typeof vi.fn>).mock.calls.length).toBe(calls);
  });
});

describe('CheckoutPage — boleto and refusals', () => {
  it('boleto: shows the digitable line and "Baixar boleto (PDF)" downloads through the API', async () => {
    const line = '23793.38128 60000.000003 00000.000400 1 00000000009990';
    billing.subscribe = vi.fn(async () => ok({
      payment: checkout({ status: 'pending', method: 'boleto', boleto: { digitableLine: line, pdfUrl: '/api/Billing/orders/77/boleto.pdf' } }),
    }));
    const createObjectURL = vi.fn(() => 'blob:boleto');
    const revokeObjectURL = vi.fn();
    Object.assign(URL, { createObjectURL, revokeObjectURL });
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);

    renderCheckout();
    await chooseMethod(/^Boleto/);
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Gerar boleto' }));
    });

    expect(billing.subscribe).toHaveBeenCalledWith('business', { method: 'boleto' });
    expect(await screen.findByLabelText('Linha digitável')).toHaveValue(line);
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Baixar boleto (PDF)' }));
    });
    expect(billing.downloadBoleto).toHaveBeenCalledWith(77);
    expect(createObjectURL).toHaveBeenCalled();
    expect(click).toHaveBeenCalled();
    click.mockRestore();
  });

  it('503 payments_unavailable shows the unavailable alert', async () => {
    billing.subscribe = vi.fn(async () => {
      throw new ApiError(503, '', null, 'payments_unavailable');
    });
    renderCheckout();
    await chooseMethod(/^PIX/);
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Gerar PIX' }));
    });

    expect(await screen.findByText('Pagamento indisponível no momento')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Gerar PIX' })).toBeDisabled();
  });
});

const billingError = (status: number, code: string, details: Partial<BillingErrorDetails> = {}, retryAfterSeconds: number | null = null) =>
  new BillingApiError(
    new ApiError(status, 'Mensagem da API', null, code, retryAfterSeconds),
    { payment: null, pendingOrderId: null, requiresPayment: false, planKey: null, ...details },
  );

describe('CheckoutPage — billing contract refusals', () => {
  it('400 billing_profile_required goes back to the payer data with the reason, then returns to PIX', async () => {
    billing.subscribe = vi.fn(async () => { throw billingError(400, 'billing_profile_required'); });
    const user = userEvent.setup();
    renderCheckout();
    await chooseMethod(/^PIX/);
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Gerar PIX' }));
    });

    expect(await screen.findByRole('heading', { name: 'Seus dados' })).toBeInTheDocument();
    expect(screen.getByText('Faltam os dados do pagador')).toBeInTheDocument();
    expect(screen.getByText(/informe o nome e o CPF\/CNPJ do pagador/)).toBeInTheDocument();
    expect(screen.queryByText('Mensagem da API')).not.toBeInTheDocument();

    await user.clear(input('checkout-payer-name'));
    await user.type(input('checkout-payer-name'), 'Ana Souza');
    await user.type(input('checkout-payer-document'), '52998224725');
    await user.click(screen.getByRole('button', { name: 'Continuar' }));

    await waitFor(() => expect(billing.updateProfile).toHaveBeenCalledWith({ name: 'Ana Souza', cpfCnpj: '52998224725' }));
    expect(await screen.findByRole('radio', { name: /^PIX/ })).toBeChecked();
    expect(screen.queryByText('Faltam os dados do pagador')).not.toBeInTheDocument();
  });

  it('409 subscription_pending loads the pending order (pendingOrderId) and shows it instead of an error', async () => {
    billing.subscribe = vi.fn(async () => { throw billingError(409, 'subscription_pending', { pendingOrderId: 55 }); });
    renderCheckout();
    await chooseMethod(/^PIX/);
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Gerar PIX' }));
    });

    await waitFor(() => expect(billing.getOrderPayment).toHaveBeenCalledWith(55));
    expect(await screen.findByLabelText('PIX copia e cola')).toHaveValue(PIX.copyPaste);
    expect(screen.getByText('Há um pedido em andamento')).toBeInTheDocument();
    expect(screen.queryByText('Não foi possível concluir')).not.toBeInTheDocument();
  });

  it('409 payment_pending with the order in the body shows it without another request', async () => {
    const pending = checkout({ orderId: 91, status: 'pending', method: 'pix', pix: PIX });
    billing.subscribe = vi.fn(async () => { throw billingError(409, 'payment_pending', { payment: pending }); });
    renderCheckout();
    await chooseMethod(/^PIX/);
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Gerar PIX' }));
    });

    expect(await screen.findByLabelText('PIX copia e cola')).toHaveValue(PIX.copyPaste);
    expect(screen.getByText('Já existe um pagamento em aberto')).toBeInTheDocument();
    expect(billing.getOrderPayment).not.toHaveBeenCalled();
  });

  it('409 subscription_pending whose order cannot be loaded keeps the clear message', async () => {
    billing.subscribe = vi.fn(async () => { throw billingError(409, 'subscription_pending', { pendingOrderId: 55 }); });
    billing.getOrderPayment = vi.fn(async () => { throw new ApiError(500, 'x'); });
    renderCheckout();
    await chooseMethod(/^PIX/);
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Gerar PIX' }));
    });

    expect(await screen.findByText('Há um pedido em andamento')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Gerar PIX' })).toBeInTheDocument();
  });

  it('429 shows the friendly "too many attempts" message', async () => {
    billing.subscribe = vi.fn(async () => { throw billingError(429, '', {}, 120); });
    renderCheckout();
    await chooseMethod(/^PIX/);
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Gerar PIX' }));
    });

    expect(await screen.findByText('Muitas tentativas seguidas')).toBeInTheDocument();
    expect(screen.getByText('Aguarde cerca de 2 min e tente de novo.')).toBeInTheDocument();
  });
});
