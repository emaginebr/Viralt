// T021: campaignEntryService — REST bodies of api/CampaignEntry and readable validation errors.
import { campaignEntryService } from '../Services/campaignEntryService';
import type { EntryMethodInsertInfo } from '../types/campaignEntry';

const response = (status: number, payload: unknown): Response =>
  ({
    ok: status >= 200 && status < 300,
    status,
    statusText: status === 200 ? 'OK' : 'Bad Request',
    headers: new Headers({ 'Content-Type': 'application/json' }),
    json: async () => payload,
    text: async () => JSON.stringify(payload),
  }) as unknown as Response;

const insertData = (overrides: Partial<EntryMethodInsertInfo> = {}): EntryMethodInsertInfo => ({
  campaignId: 12,
  entryType: 1,
  title: 'Visite nosso site',
  entries: 3,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 5,
  sortOrder: 0,
  targetUrl: 'https://exemplo.com',
  icon: null,
  ...overrides,
});

describe('campaignEntryService', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  const lastCall = (): { url: string; init: RequestInit } => {
    const [url, init] = fetchMock.mock.calls[fetchMock.mock.calls.length - 1] as [string, RequestInit];
    return { url, init };
  };

  it('insert posts the definition with unlockAfterPoints and unwraps the DTO', async () => {
    fetchMock.mockResolvedValue(response(200, { ...insertData(), entryId: 45, icon: 'visit-page', entryLabel: null }));

    const result = await campaignEntryService.insert(insertData());

    const { url, init } = lastCall();
    expect(url).toMatch(/\/api\/CampaignEntry\/insert$/);
    expect(init.method).toBe('POST');
    // The answer fields of feature 008 always go in the body (`null` when the type does not use them).
    expect(JSON.parse(init.body as string)).toEqual({
      ...insertData(), entryId: 0,
      entryLabel: null, entryValue: null, instructions: null, eventStartAt: null, eventEndAt: null,
      referralLimit: null, minPreviousCampaigns: null, survey: null,
      // Feature 011: Instagram field (`null` outside the tag-friends action); no requireVerification.
      minMentions: null,
      // Feature 014: content link unless the task uses the brand profile.
      useBrandProfile: false,
    });
    expect(result.sucesso).toBe(true);
    expect(result.entryMethod).toMatchObject({ entryId: 45, unlockAfterPoints: 5, icon: 'visit-page' });
  });

  it('insert sends the answer fields (secret code as typed, event dates)', async () => {
    const data = insertData({
      entryType: 8, targetUrl: null, entryValue: 'VIRALT2026', instructions: 'Dito na live',
      eventStartAt: null, eventEndAt: null,
    });
    fetchMock.mockResolvedValue(response(200, { ...data, entryId: 50 }));

    const result = await campaignEntryService.insert(data);

    expect(JSON.parse(lastCall().init.body as string)).toMatchObject({
      entryType: 8, entryValue: 'VIRALT2026', instructions: 'Dito na live', entryLabel: null,
    });
    expect(result.entryMethod).toMatchObject({ entryId: 50, entryValue: 'VIRALT2026', instructions: 'Dito na live' });
  });

  it('list reads GET /list/{campaignId} with the secret code, sorted by sortOrder', async () => {
    fetchMock.mockResolvedValue(response(200, [
      { ...insertData({ entryType: 49, sortOrder: 1 }), entryId: 9, eventStartAt: '2026-12-20T22:00:00', eventEndAt: null },
      { ...insertData({ entryType: 8, sortOrder: 0 }), entryId: 8, entryValue: 'VIRALT2026' },
    ]));

    const result = await campaignEntryService.list(12);

    const { url, init } = lastCall();
    expect(url).toMatch(/\/api\/CampaignEntry\/list\/12$/);
    expect(init.method ?? 'GET').toBe('GET');
    expect(result.sucesso).toBe(true);
    expect(result.entryMethods.map((entry) => entry.entryId)).toEqual([8, 9]);
    expect(result.entryMethods[0].entryValue).toBe('VIRALT2026');
    expect(result.entryMethods[1].eventStartAt).toBe('2026-12-20T22:00:00');
  });

  it('list reads the Instagram fields and the stats of each task (feature 011)', async () => {
    fetchMock.mockResolvedValue(response(200, [
      {
        ...insertData({ entryType: 55, targetUrl: 'https://www.instagram.com/p/C1a2B3c4D5e/' }),
        entryId: 7, minMentions: 2, stats: { approved: 12, pending: 0, rejected: 0 },
      },
      { ...insertData({ sortOrder: 1 }), entryId: 8 },
    ]));

    const result = await campaignEntryService.list(12);

    expect(result.entryMethods[0]).toMatchObject({
      entryId: 7, minMentions: 2, stats: { approved: 12, pending: 0, rejected: 0 },
    });
    expect(result.entryMethods[0]).not.toHaveProperty('requireVerification');
    expect(result.entryMethods[1]).toMatchObject({ minMentions: null, stats: null });
  });

  it('a mandatory action is sent with unlockAfterPoints 0', async () => {
    fetchMock.mockResolvedValue(response(200, { ...insertData({ mandatory: true, unlockAfterPoints: 0 }), entryId: 46 }));

    await campaignEntryService.update({ ...insertData({ mandatory: true, unlockAfterPoints: 3 }), entryId: 46 });

    const { url, init } = lastCall();
    expect(url).toMatch(/\/api\/CampaignEntry\/update$/);
    expect(JSON.parse(init.body as string)).toMatchObject({ entryId: 46, mandatory: true, unlockAfterPoints: 0 });
  });

  it('a 400 with erros[] becomes an Error with mensagem and every item', async () => {
    fetchMock.mockResolvedValue(response(400, {
      sucesso: false,
      mensagem: 'Método de pontuar inválido',
      erros: ['entryType: tipo de ação indisponível', 'targetUrl: URL inválida'],
    }));

    await expect(campaignEntryService.insert(insertData())).rejects.toThrow(
      'Método de pontuar inválido: entryType: tipo de ação indisponível; targetUrl: URL inválida',
    );
  });

  it('a 400 ProblemDetails (model binding) becomes a readable Error', async () => {
    fetchMock.mockResolvedValue(response(400, {
      title: 'One or more validation errors occurred.',
      errors: { entries: ['The value is invalid.'] },
    }));

    await expect(campaignEntryService.insert(insertData())).rejects.toThrow(
      'One or more validation errors occurred.: entries: The value is invalid.',
    );
  });

  it('a 200 { sucesso: false } is a failed result, not an exception', async () => {
    fetchMock.mockResolvedValue(response(200, { sucesso: false, mensagem: 'CampaignEntry is empty' }));

    const result = await campaignEntryService.insert(insertData());

    expect(result).toEqual({ sucesso: false, mensagem: 'CampaignEntry is empty', erros: null, entryMethod: null });
  });

  it('reorder posts [{ entryId, sortOrder }] and delete uses DELETE /delete/{id}', async () => {
    fetchMock.mockResolvedValue(response(200, { sucesso: true, mensagem: 'ok' }));

    await campaignEntryService.reorder([{ entryId: 2, sortOrder: 0 }, { entryId: 1, sortOrder: 1 }]);
    let call = lastCall();
    expect(call.url).toMatch(/\/api\/CampaignEntry\/reorder$/);
    expect(JSON.parse(call.init.body as string)).toEqual([{ entryId: 2, sortOrder: 0 }, { entryId: 1, sortOrder: 1 }]);

    const result = await campaignEntryService.delete(2);
    call = lastCall();
    expect(call.url).toMatch(/\/api\/CampaignEntry\/delete\/2$/);
    expect(call.init.method).toBe('DELETE');
    expect(result.sucesso).toBe(true);
  });
});
