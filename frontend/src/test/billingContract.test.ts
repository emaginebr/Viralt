// Feature 017: billing error contract (`BillingErrorResult`: code, payment, pendingOrderId,
// requiresPayment, planKey), 429 on the billing write routes, and `PUT subscription/card`
// (`card`, `cardSaved`, `cardSavedMessage`). fetch is mocked; texts come from the real pt file.
import type { TFunction } from 'i18next';
import { BillingApiError, billingService } from '../Services/billingService';
import { AUTH_STORAGE_KEY, ApiError } from '../Services/apiHelpers';
import { toBillingError } from '../Components/billing/billingErrors';
import { t as ptT } from './ptI18nMock';
import type { AuthSession } from '../types/auth';

const t = ptT as unknown as TFunction;

const jsonResponse = (payload: unknown, status: number = 200, headers: Record<string, string> = {}): Response =>
  ({
    ok: status >= 200 && status < 300,
    status,
    statusText: status < 300 ? 'OK' : 'Error',
    headers: new Headers({ 'Content-Type': 'application/json', ...headers }),
    json: async () => payload,
    text: async () => (payload === undefined ? '' : JSON.stringify(payload)),
  }) as unknown as Response;

const session: AuthSession = {
  token: 'jwt-abc',
  expiresAt: new Date(Date.now() + 86400000).toISOString(),
  user: { userId: 7, name: 'Ana', email: 'ana@example.com' },
};

const card = {
  holderName: 'ANA', number: '4111111111111111', expiryMonth: '12', expiryYear: '2030', ccv: '123',
};
const holder = {
  name: 'Ana', email: 'ana@example.com', cpfCnpj: '52998224725', postalCode: '01001000', addressNumber: '10', phone: '11999999999',
};

describe('billingService — BillingErrorResult', () => {
  let fetchMock: ReturnType<typeof vi.fn>;
  const lastCall = (): [string, RequestInit] => fetchMock.mock.calls[fetchMock.mock.calls.length - 1] as [string, RequestInit];

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session));
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    localStorage.clear();
  });

  const subscribeError = async (): Promise<BillingApiError> =>
    billingService.subscribe('business', { method: 'pix' }).catch((e: unknown) => e) as Promise<BillingApiError>;

  it('409 subscription_pending carries pendingOrderId (and is still an ApiError)', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      sucesso: false, code: 'subscription_pending', mensagem: 'Há um pedido em andamento.', pendingOrderId: 55,
    }, 409));

    const error = await subscribeError();

    expect(error).toBeInstanceOf(BillingApiError);
    expect(error).toBeInstanceOf(ApiError);
    expect(error.status).toBe(409);
    expect(error.code).toBe('subscription_pending');
    expect(error.message).toBe('Há um pedido em andamento.');
    expect(error.pendingOrderId).toBe(55);
    expect(error.payment).toBeNull();
    expect(error.requiresPayment).toBe(false);
  });

  it('402 payment_refused carries the order in payment', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      sucesso: false, code: 'payment_refused', mensagem: 'Pagamento recusado.',
      payment: { orderId: 42, status: 'refused', method: 'credit_card', amount: 99.9, message: 'Cartão recusado.' },
    }, 402));

    const error = await subscribeError();

    expect(error.code).toBe('payment_refused');
    expect(error.payment).toMatchObject({ orderId: 42, status: 'refused', method: 'credit_card', message: 'Cartão recusado.' });
  });

  it('402 payment_required on PUT plan carries requiresPayment and planKey', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      sucesso: false, code: 'payment_required', mensagem: 'Precisa de pagamento.', requiresPayment: true, planKey: 'enterprise',
    }, 402));

    const error = await billingService.changePlan('enterprise').catch((e: unknown) => e) as BillingApiError;

    expect(lastCall()[1].method).toBe('PUT');
    expect(JSON.parse(lastCall()[1].body as string)).toEqual({ planKey: 'enterprise' });
    expect(error.requiresPayment).toBe(true);
    expect(error.planKey).toBe('enterprise');
    expect(toBillingError(t, error)).toMatchObject({ kind: 'paymentRequired', planKey: 'enterprise' });
  });

  it('400 billing_profile_required maps to the payer-data view with a clear text', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: false, code: 'billing_profile_required', mensagem: 'x' }, 400));

    const view = toBillingError(t, await subscribeError());

    expect(view.kind).toBe('profileRequired');
    expect(view.title).toBe('Faltam os dados do pagador');
    expect(view.message).toMatch(/CPF\/CNPJ do pagador/);
  });

  it('409 payment_pending exposes the order of the body as the pending order', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      sucesso: false, code: 'payment_pending', payment: { orderId: 91, status: 'pending', method: 'pix', amount: 49.9 },
    }, 409));

    const view = toBillingError(t, await subscribeError());

    expect(view.kind).toBe('paymentPending');
    expect(view.pendingOrderId).toBe(91);
    expect(view.payment?.orderId).toBe(91);
  });

  it('429 (rate limit, empty body) becomes a friendly message, with the wait when Retry-After is sent', async () => {
    fetchMock.mockResolvedValue(jsonResponse(undefined, 429, { 'Retry-After': '90' }));

    const error = await subscribeError();
    expect(error.status).toBe(429);
    const view = toBillingError(t, error);

    expect(view.kind).toBe('rateLimited');
    expect(view.title).toBe('Muitas tentativas seguidas');
    expect(view.message).toBe('Aguarde cerca de 2 min e tente de novo.');

    fetchMock.mockResolvedValue(jsonResponse(undefined, 429));
    expect(toBillingError(t, await subscribeError()).message).toBe('Aguarde um minuto e tente de novo.');
  });

  it('a non-JSON error body keeps the defaults of the extras', async () => {
    fetchMock.mockResolvedValue({
      ok: false, status: 500, statusText: 'Error', headers: new Headers(), text: async () => '<html>oops</html>',
    } as unknown as Response);

    const error = await subscribeError();

    expect(error).toBeInstanceOf(BillingApiError);
    expect(error).toMatchObject({ payment: null, pendingOrderId: null, requiresPayment: false, planKey: null });
    expect(toBillingError(t, error).kind).toBe('generic');
  });
});

describe('billingService.updateSubscriptionCard', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session));
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    localStorage.clear();
  });

  it('sends saveCard and maps card, cardSaved and cardSavedMessage', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      sucesso: true, mensagem: 'Cartão trocado.',
      card: { brand: 'VISA', last4: '1111', createdAt: '2026-12-13T10:00:00' },
      cardSaved: false, cardSavedMessage: 'Não foi possível salvar o cartão agora.',
    }));

    const result = await billingService.updateSubscriptionCard(card, holder, true);

    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toMatch(/\/api\/Billing\/subscription\/card$/);
    expect(init.method).toBe('PUT');
    expect(JSON.parse(init.body as string)).toEqual({ creditCard: card, creditCardHolder: holder, saveCard: true });
    expect(result.card).toEqual({ brand: 'VISA', last4: '1111', createdAt: '2026-12-13T10:00:00' });
    expect(result.cardSaved).toBe(false);
    expect(result.cardSavedMessage).toBe('Não foi possível salvar o cartão agora.');
  });

  it('without saveCard the answer has no cardSaved (null) and saveCard is sent as false', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      sucesso: true, card: { brand: 'MASTERCARD', last4: '4444', createdAt: '2026-12-13T10:00:00' },
    }));

    const result = await billingService.updateSubscriptionCard(card, holder);

    expect(JSON.parse((fetchMock.mock.calls[0] as [string, RequestInit])[1].body as string).saveCard).toBe(false);
    expect(result.cardSaved).toBeNull();
    expect(result.cardSavedMessage).toBeNull();
  });
});
