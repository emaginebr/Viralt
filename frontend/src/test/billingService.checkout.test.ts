// T023 (feature 017): checkout routes of billingService — subscribe body/headers and mapping,
// refusal codes (ApiError.code), order payment polling mapping (PIX/boleto), boleto PDF only from
// the API itself, and the authenticated PDF download. fetch is mocked.
import { billingService } from '../Services/billingService';
import { AUTH_STORAGE_KEY, ApiError } from '../Services/apiHelpers';
import type { AuthSession } from '../types/auth';

const jsonResponse = (payload: unknown, status: number = 200): Response =>
  ({
    ok: status >= 200 && status < 300,
    status,
    statusText: status < 300 ? 'OK' : 'Error',
    headers: new Headers({ 'Content-Type': 'application/json' }),
    json: async () => payload,
    text: async () => (payload === undefined ? '' : JSON.stringify(payload)),
  }) as unknown as Response;

const session: AuthSession = {
  token: 'jwt-abc',
  expiresAt: new Date(Date.now() + 86400000).toISOString(),
  user: { userId: 7, name: 'Ana', email: 'ana@example.com' },
};

const QR = 'data:image/png;base64,iVBORw0KGgo=';

describe('billingService checkout', () => {
  let fetchMock: ReturnType<typeof vi.fn>;
  const lastCall = (): [string, RequestInit] => fetchMock.mock.calls[fetchMock.mock.calls.length - 1] as [string, RequestInit];
  const lastHeaders = (): Record<string, string> => (lastCall()[1]?.headers ?? {}) as Record<string, string>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session));
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    localStorage.clear();
  });

  it('subscribe posts { planKey, payment } with the Bearer token and maps the PaymentCheckout', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      sucesso: true,
      payment: {
        orderId: 42, status: 'PAID', method: 'credit_card', amount: 99.9, listAmount: 99.9, prorationCredit: 0,
        dueDate: '2026-12-13', pix: null, boleto: null, card: { brand: 'VISA', last4: '1111' },
        message: null, cardSaved: true, cardSavedMessage: null,
      },
    }, 201));
    const payment = {
      method: 'credit_card' as const,
      creditCard: { holderName: 'ANA', number: '4111111111111111', expiryMonth: '12', expiryYear: '2030', ccv: '123' },
      creditCardHolder: { name: 'Ana', email: 'ana@example.com', cpfCnpj: '52998224725', postalCode: '01001000', addressNumber: '10', phone: '11999999999' },
      saveCard: false,
    };

    const result = await billingService.subscribe('business', payment);

    const [url, init] = lastCall();
    expect(url).toMatch(/\/api\/Billing\/subscription$/);
    expect(init.method).toBe('POST');
    expect(lastHeaders().Authorization).toBe('Bearer jwt-abc');
    expect(JSON.parse(String(init.body))).toEqual({ planKey: 'business', payment });
    expect(result.payment).toMatchObject({
      orderId: 42, status: 'paid', method: 'credit_card', amount: 99.9, cardSaved: true,
      card: { brand: 'VISA', last4: '1111' },
    });
  });

  it('402 payment_refused becomes an ApiError with the code and the API message', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: false, code: 'payment_refused', mensagem: 'Pagamento recusado.' }, 402));

    const error = await billingService.subscribe('business', { method: 'credit_card', useSavedCard: true }).catch((e: unknown) => e);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).status).toBe(402);
    expect((error as ApiError).code).toBe('payment_refused');
    expect((error as ApiError).message).toBe('Pagamento recusado.');
  });

  it('getOrderPayment maps a pending PIX', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      sucesso: true,
      payment: {
        orderId: 9, status: 'pending', method: 'pix', amount: 40.06, listAmount: 99.9, prorationCredit: 59.84,
        pix: { qrCodeImage: QR, copyPaste: '00020126PIX', expiresAt: '2026-12-14T02:59:00' },
      },
    }));

    const result = await billingService.getOrderPayment(9);

    expect(lastCall()[0]).toMatch(/\/api\/Billing\/orders\/9\/payment$/);
    expect(lastHeaders().Authorization).toBe('Bearer jwt-abc');
    expect(result.payment).toMatchObject({
      orderId: 9, status: 'pending', method: 'pix', amount: 40.06, prorationCredit: 59.84,
      pix: { qrCodeImage: QR, copyPaste: '00020126PIX', expiresAt: '2026-12-14T02:59:00' },
      boleto: null,
    });
  });

  it('getOrderPayment maps kind, upcoming and canCancel of a renewal (feature 019)', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      payment: {
        orderId: 11, kind: 'renewal', upcoming: true, canCancel: false, status: 'pending', method: 'pix', amount: 49.9,
        pix: { qrCodeImage: QR, copyPaste: '00020126PIX', expiresAt: '2027-01-08T02:59:00' },
      },
    }));

    const result = await billingService.getOrderPayment(11);

    expect(result.payment).toMatchObject({ orderId: 11, kind: 'renewal', upcoming: true, canCancel: false });
  });

  it('without canCancel from the server, only a pending first payment/upgrade by PIX or boleto can be canceled', async () => {
    fetchMock.mockResolvedValueOnce(jsonResponse({ payment: { orderId: 12, kind: 'upgrade', status: 'pending', method: 'pix', amount: 9.9 } }));
    expect((await billingService.getOrderPayment(12)).payment).toMatchObject({ canCancel: true, upcoming: false });
    fetchMock.mockResolvedValueOnce(jsonResponse({ payment: { orderId: 13, kind: 'renewal', status: 'pending', method: 'pix', amount: 9.9 } }));
    expect((await billingService.getOrderPayment(13)).payment).toMatchObject({ canCancel: false });
  });

  it('getOrderPayment maps a boleto and keeps a pdfUrl of the API itself', async () => {
    fetchMock.mockResolvedValue(jsonResponse({
      payment: {
        orderId: 10, status: 'pending', method: 'boleto', amount: 99.9,
        boleto: { digitableLine: '23793.38128 60000.000003 00000.000400 1 00000000009990', pdfUrl: '/api/Billing/orders/10/boleto.pdf' },
      },
    }));

    const result = await billingService.getOrderPayment(10);

    expect(result.payment?.boleto).toEqual({
      digitableLine: '23793.38128 60000.000003 00000.000400 1 00000000009990',
      pdfUrl: '/api/Billing/orders/10/boleto.pdf',
    });
  });

  it('drops a boleto pdfUrl outside /api/ (external host, javascript:) and a non data: QR image', async () => {
    fetchMock.mockResolvedValueOnce(jsonResponse({
      payment: { orderId: 11, status: 'pending', method: 'boleto', boleto: { digitableLine: '123', pdfUrl: 'https://provider.example/boleto/abc' } },
    }));
    fetchMock.mockResolvedValueOnce(jsonResponse({
      payment: { orderId: 12, status: 'pending', method: 'boleto', boleto: { digitableLine: '123', pdfUrl: 'javascript:alert(1)' } },
    }));
    fetchMock.mockResolvedValueOnce(jsonResponse({
      payment: { orderId: 13, status: 'pending', method: 'pix', pix: { qrCodeImage: 'https://evil.example/qr.png', copyPaste: 'abc' } },
    }));

    expect((await billingService.getOrderPayment(11)).payment?.boleto?.pdfUrl).toBeNull();
    expect((await billingService.getOrderPayment(12)).payment?.boleto?.pdfUrl).toBeNull();
    expect((await billingService.getOrderPayment(13)).payment?.pix?.qrCodeImage).toBe('');
  });

  it('downloadBoleto fetches the PDF from the API with the token and returns a Blob', async () => {
    const blob = new Blob(['%PDF-1.4'], { type: 'application/pdf' });
    fetchMock.mockResolvedValue({ ok: true, status: 200, blob: async () => blob } as unknown as Response);

    const result = await billingService.downloadBoleto(10);

    expect(lastCall()[0]).toMatch(/\/api\/Billing\/orders\/10\/boleto\.pdf$/);
    expect(lastHeaders().Authorization).toBe('Bearer jwt-abc');
    expect(lastHeaders()['Content-Type']).toBeUndefined();
    expect(result).toBe(blob);
  });

  it('downloadBoleto throws an ApiError when the API refuses', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: false, mensagem: 'Pedido não encontrado.' }, 404));
    await expect(billingService.downloadBoleto(99)).rejects.toBeInstanceOf(ApiError);
  });
});
