// T018 (feature 007): imageService.uploadCampaignImage — XMLHttpRequest upload with progress,
// Bearer header, API error message, 401 (expired session) and client-side validation.
import ImageService, {
  ImageUploadError, MAX_IMAGE_BYTES, imageService, validateImageFile,
} from '../Services/imageService';
import { AUTH_STORAGE_KEY, AUTH_UNAUTHORIZED_EVENT } from '../Services/apiHelpers';
import { resolveImageSrc } from '../Services/imageUrl';
import type { AuthSession } from '../types/auth';

/** Minimal XMLHttpRequest stand-in: records the request and lets the test answer it. */
class FakeXhr {
  static instances: FakeXhr[] = [];

  method = '';
  url = '';
  headers: Record<string, string> = {};
  body: unknown = null;
  status = 0;
  responseText = '';
  aborted = false;
  upload: { onprogress: ((event: ProgressEvent) => void) | null } = { onprogress: null };
  onload: (() => void) | null = null;
  onerror: (() => void) | null = null;
  ontimeout: (() => void) | null = null;
  onabort: (() => void) | null = null;

  constructor() {
    FakeXhr.instances.push(this);
  }

  open(method: string, url: string): void {
    this.method = method;
    this.url = url;
  }

  setRequestHeader(name: string, value: string): void {
    this.headers[name] = value;
  }

  send(body: unknown): void {
    this.body = body;
  }

  abort(): void {
    this.aborted = true;
    this.onabort?.();
  }

  progress(loaded: number, total: number, lengthComputable: boolean = true): void {
    this.upload.onprogress?.({ loaded, total, lengthComputable } as ProgressEvent);
  }

  respond(status: number, body: unknown): void {
    this.status = status;
    this.responseText = typeof body === 'string' ? body : JSON.stringify(body);
    this.onload?.();
  }

  fail(): void {
    this.onerror?.();
  }
}

const lastXhr = (): FakeXhr => FakeXhr.instances[FakeXhr.instances.length - 1];

const imageFile = (name: string = 'logo.png', type: string = 'image/png', size?: number): File => {
  const file = new File(['png-bytes'], name, { type });
  if (size !== undefined) Object.defineProperty(file, 'size', { value: size });
  return file;
};

const session: AuthSession = {
  token: 'jwt-abc',
  expiresAt: new Date(Date.now() + 86400000).toISOString(),
  user: { userId: 7, name: 'Ana', email: 'ana@example.com' },
};

const KEY = 'campaigns/7/0123456789abcdef0123456789abcdef.png';
const URL_OK = 'https://cdn.example/viralt/campaigns/7/0123456789abcdef0123456789abcdef.png';

describe('imageService.uploadCampaignImage', () => {
  beforeEach(() => {
    FakeXhr.instances = [];
    vi.stubGlobal('XMLHttpRequest', FakeXhr);
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session));
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    localStorage.clear();
  });

  it('posts the file as multipart to /api/Image/campaign with the Bearer token and reports progress', async () => {
    const onProgress = vi.fn();
    const file = imageFile();
    const promise = imageService.uploadCampaignImage(file, { onProgress });

    const xhr = lastXhr();
    expect(xhr.method).toBe('POST');
    expect(xhr.url).toMatch(/\/api\/Image\/campaign$/);
    expect(xhr.headers.Authorization).toBe('Bearer jwt-abc');
    // The browser sets the multipart Content-Type (with the boundary).
    expect(xhr.headers['Content-Type']).toBeUndefined();
    expect(xhr.body).toBeInstanceOf(FormData);
    expect((xhr.body as FormData).get('file')).toBeInstanceOf(File);

    xhr.progress(45, 100);
    xhr.progress(10, 0, false); // unknown total: not reported
    xhr.progress(100, 100);
    expect(onProgress.mock.calls).toEqual([[45], [100]]);

    xhr.respond(200, { sucesso: true, key: KEY, url: URL_OK });
    await expect(promise).resolves.toEqual({ key: KEY, url: URL_OK });
  });

  it('turns the API "mensagem" into the error (400)', async () => {
    const promise = imageService.uploadCampaignImage(imageFile());
    lastXhr().respond(400, { sucesso: false, mensagem: 'Formato de imagem não suportado (use JPG, PNG, GIF ou WEBP)' });

    const error = await promise.catch((err: unknown) => err);
    expect(error).toBeInstanceOf(ImageUploadError);
    expect(error).toMatchObject({
      code: 'server',
      status: 400,
      message: 'Formato de imagem não suportado (use JPG, PNG, GIF ou WEBP)',
    });
  });

  it('a 502 with a generic body is a server error with status 502', async () => {
    const promise = imageService.uploadCampaignImage(imageFile());
    lastXhr().respond(502, { sucesso: false, mensagem: 'Falha ao armazenar a imagem' });
    await expect(promise).rejects.toMatchObject({ code: 'server', status: 502 });
  });

  it('a 200 without a key is refused (server error)', async () => {
    const promise = imageService.uploadCampaignImage(imageFile());
    lastXhr().respond(200, { sucesso: false, mensagem: 'Nenhum arquivo enviado' });
    await expect(promise).rejects.toMatchObject({ code: 'server', message: 'Nenhum arquivo enviado' });
  });

  it('401 runs the expired-session flow (custom handler)', async () => {
    const onUnauthorized = vi.fn();
    const service = new ImageService({ onUnauthorized });
    const promise = service.uploadCampaignImage(imageFile());
    lastXhr().respond(401, '');

    await expect(promise).rejects.toMatchObject({ code: 'unauthorized', status: 401 });
    expect(onUnauthorized).toHaveBeenCalledTimes(1);
  });

  it('401 with the default instance clears the session and notifies the AuthProvider', async () => {
    const listener = vi.fn();
    window.addEventListener(AUTH_UNAUTHORIZED_EVENT, listener);
    const promise = imageService.uploadCampaignImage(imageFile());
    lastXhr().respond(401, '');

    await expect(promise).rejects.toMatchObject({ code: 'unauthorized' });
    expect(localStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
    expect(listener).toHaveBeenCalledTimes(1);
    window.removeEventListener(AUTH_UNAUTHORIZED_EVENT, listener);
  });

  it('network failure → code network', async () => {
    const promise = imageService.uploadCampaignImage(imageFile());
    lastXhr().fail();
    await expect(promise).rejects.toMatchObject({ code: 'network' });
  });

  it('the AbortSignal aborts the request → code aborted', async () => {
    const controller = new AbortController();
    const promise = imageService.uploadCampaignImage(imageFile(), { signal: controller.signal });
    controller.abort();

    await expect(promise).rejects.toMatchObject({ code: 'aborted' });
    expect(lastXhr().aborted).toBe(true);
  });

  it('refuses a file larger than 5 MB before sending', async () => {
    const promise = imageService.uploadCampaignImage(imageFile('big.jpg', 'image/jpeg', MAX_IMAGE_BYTES + 1));
    await expect(promise).rejects.toMatchObject({ code: 'size', size: MAX_IMAGE_BYTES + 1 });
    expect(FakeXhr.instances).toHaveLength(0);
  });

  it('refuses SVG, PDF and other types before sending', async () => {
    await expect(imageService.uploadCampaignImage(imageFile('x.svg', 'image/svg+xml'))).rejects.toMatchObject({ code: 'type' });
    await expect(imageService.uploadCampaignImage(imageFile('x.pdf', 'application/pdf'))).rejects.toMatchObject({ code: 'type' });
    expect(FakeXhr.instances).toHaveLength(0);
  });
});

describe('validateImageFile', () => {
  it('accepts JPG, PNG, GIF and WEBP up to 5 MB', () => {
    for (const [name, type] of [['a.jpg', 'image/jpeg'], ['a.png', 'image/png'], ['a.gif', 'image/gif'], ['a.webp', 'image/webp']]) {
      expect(validateImageFile(imageFile(name, type, MAX_IMAGE_BYTES))).toBeNull();
    }
  });

  it('falls back to the extension when the browser gives no type', () => {
    expect(validateImageFile(imageFile('photo.JPEG', ''))).toBeNull();
    expect(validateImageFile(imageFile('doc.svg', ''))?.code).toBe('type');
  });
});

describe('resolveImageSrc', () => {
  it('prefers the resolved URL, accepts a legacy link and never returns a bare key', () => {
    expect(resolveImageSrc(URL_OK, KEY)).toBe(URL_OK);
    expect(resolveImageSrc(null, 'https://old.example/logo.png')).toBe('https://old.example/logo.png');
    expect(resolveImageSrc(null, KEY)).toBeNull();
    expect(resolveImageSrc(undefined, '')).toBeNull();
  });
});
