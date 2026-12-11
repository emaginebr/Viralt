import { describe, expect, it } from 'vitest';
import {
  DEFAULT_THEME_PRIMARY_COLOR, DEFAULT_THEME_SECONDARY_COLOR, campaignToFormState, toEntryFormItem, toImageValue,
  toPrizeFormItem,
} from '../Services/campaignFormMapping';
import { buildPreviewModel } from '../Services/campaignPreviewModel';
import {
  DEFAULT_APPEARANCE, toEntryFormItem as formStateToEntryFormItem, toImageValue as formStateToImageValue,
} from '../Pages/CampaignBuilderPage/formState';
import type { CampaignInfo } from '../types/campaign';
import type { EntryMethod } from '../types/campaignEntry';
import type { PrizeInfo } from '../types/prize';

const campaign = (overrides: Partial<CampaignInfo> = {}): CampaignInfo => ({
  campaignId: 12,
  userId: 3,
  title: 'Sorteio de verão',
  description: 'Descrição',
  startTime: '2027-01-10T12:00',
  endTime: '2027-01-20T12:00',
  status: 2,
  nameRequired: true,
  emailRequired: false,
  phoneRequired: true,
  minAge: null,
  bgImage: 'campaigns/3/bg.webp',
  topImage: '',
  youtubeUrl: '',
  customCss: '.x{}',
  minEntry: null,
  slug: 'verao',
  timezone: 'America/Sao_Paulo',
  maxEntriesPerUser: null,
  winnerCount: 2,
  isPublished: true,
  password: null,
  themePrimaryColor: '#123456',
  themeSecondaryColor: null,
  themeBgColor: '#ffffff',
  themeFont: null,
  logoImage: null,
  termsUrl: 'https://example.com/termos',
  redirectUrl: null,
  welcomeEmailEnabled: true,
  welcomeEmailSubject: 'Oi',
  welcomeEmailBody: null,
  geoCountries: 'BR',
  blockVpn: true,
  requireEmailVerification: true,
  entryType: 1,
  totalEntries: 10,
  totalParticipants: 7,
  viewCount: 100,
  gaTrackingId: null,
  fbPixelId: 'fb1',
  tiktokPixelId: null,
  gtmId: null,
  brandId: null,
  language: 'pt',
  bgImageUrl: 'https://cdn.example/bg.webp',
  bgImageMode: 2,
  bgOverlay: 7,
  brand: { brandId: 5, name: 'Marca', logoImageUrl: 'https://cdn.example/logo.png' },
  ...overrides,
} as CampaignInfo);

const entry = (overrides: Partial<EntryMethod>): EntryMethod => ({
  entryId: 40, campaignId: 12, entryType: 1, title: 'Visite o site', entries: 2, daily: false, mandatory: false,
  unlockAfterPoints: 0, sortOrder: 0, targetUrl: 'https://example.com', icon: null, ...overrides,
});

const prize = (overrides: Partial<PrizeInfo>): PrizeInfo => ({
  prizeId: 70, campaignId: 12, title: 'Fone', description: null, image: 'campaigns/3/p.png', quantity: 1,
  prizeType: 0, couponCode: null, sortOrder: 1, minEntriesRequired: null, imageUrl: 'https://cdn.example/p.png',
  ...overrides,
});

describe('campaignFormMapping', () => {
  it('formState keeps re-exporting the moved helpers', () => {
    expect(formStateToEntryFormItem).toBe(toEntryFormItem);
    expect(formStateToImageValue).toBe(toImageValue);
    expect(DEFAULT_APPEARANCE.themePrimaryColor).toBe(DEFAULT_THEME_PRIMARY_COLOR);
    expect(DEFAULT_APPEARANCE.themeSecondaryColor).toBe(DEFAULT_THEME_SECONDARY_COLOR);
  });

  it('maps the saved campaign to every builder step', () => {
    const form = campaignToFormState(campaign(), [], []);
    expect(form.basic).toEqual({
      brandId: 5, title: 'Sorteio de verão', description: 'Descrição', startTime: '2027-01-10T12:00',
      endTime: '2027-01-20T12:00', timezone: 'America/Sao_Paulo', entryType: 1, winnerCount: 2, password: '',
    });
    // E-mail verification implies the e-mail field.
    expect(form.login).toEqual({
      nameRequired: true, emailRequired: true, phoneRequired: true, requireEmailVerification: true,
    });
    expect(form.appearance).toEqual({
      themePrimaryColor: '#123456',
      themeSecondaryColor: DEFAULT_THEME_SECONDARY_COLOR,
      // Legacy white = brand default.
      themeBgColor: '',
      themeFont: '',
      // Feature 015 (R7): no logo in the form (it is the brand logo).
      topImage: null,
      bgImage: { key: 'campaigns/3/bg.webp', url: 'https://cdn.example/bg.webp' },
      bgImageMode: 2,
      // Unknown overlay falls back to Medium.
      bgOverlay: 2,
      customCss: '.x{}',
    });
    expect(form.settings).toEqual({
      termsUrl: 'https://example.com/termos', redirectUrl: '', geoCountries: 'BR', blockVpn: true,
      welcomeEmailEnabled: true, welcomeEmailSubject: 'Oi', welcomeEmailBody: '', gaTrackingId: '',
      fbPixelId: 'fb1', tiktokPixelId: '', gtmId: '',
    });
    expect(form.entryItems).toEqual([]);
    expect(form.prizeItems).toEqual([]);
  });

  it('prefers the campaign brandId and falls back to defaults on empty values', () => {
    const form = campaignToFormState(
      campaign({ brandId: 9, entryType: null, winnerCount: null, themePrimaryColor: null, themeBgColor: '#000000' }),
      [], [],
    );
    expect(form.basic).toMatchObject({ brandId: 9, entryType: 1, winnerCount: 1 });
    expect(form.appearance).toMatchObject({ themePrimaryColor: DEFAULT_THEME_PRIMARY_COLOR, themeBgColor: '#000000' });
    expect(campaignToFormState(campaign({ brand: null }), [], []).basic.brandId).toBeNull();
  });

  it('maps the tasks in order, forcing the brand profile on Instagram follow profile', () => {
    const form = campaignToFormState(campaign(), [
      entry({ entryId: 40 }),
      entry({ entryId: 41, entryType: 2, title: 'Siga', targetUrl: 'https://www.instagram.com/marca/' }),
    ], []);
    expect(form.entryItems.map((item) => item.key)).toEqual(['saved-40', 'saved-41']);
    expect(form.entryItems[0]).toEqual(toEntryFormItem(entry({ entryId: 40 }), 'America/Sao_Paulo'));
    expect(form.entryItems[0].useBrandProfile).toBe(false);
    expect(form.entryItems[1].useBrandProfile).toBe(true);
  });

  it('maps the prizes with sequential keys or the given key source', () => {
    const prizes = [prize({ prizeId: 70 }), prize({ prizeId: 71, couponCode: 'X1', description: 'D', image: null })];
    expect(campaignToFormState(campaign(), [], prizes).prizeItems.map((p) => p.key)).toEqual([1, 2]);

    let next = 100;
    const form = campaignToFormState(campaign(), [], prizes, { nextPrizeKey: () => ++next });
    expect(form.prizeItems).toEqual([
      toPrizeFormItem(prizes[0], 101),
      {
        key: 102, prizeId: 71, minEntriesRequired: null, title: 'Fone', description: 'D', image: null,
        quantity: 1, prizeType: 0, couponCode: 'X1', sortOrder: 1,
      },
    ]);
    expect(form.prizeItems[0]).toMatchObject({
      description: '', couponCode: '', image: { key: 'campaigns/3/p.png', url: 'https://cdn.example/p.png' },
    });
  });

  it('feeds the builder preview model', () => {
    const c = campaign();
    const model = buildPreviewModel(
      campaignToFormState(c, [entry({ entryId: 40 })], [prize({})]),
      c,
      { brand: c.brand ?? null },
    );
    expect(model.campaign.campaignId).toBe(12);
    expect(model.campaign.title).toBe('Sorteio de verão');
    expect(model.entryMethods).toHaveLength(1);
    expect(model.prizes).toHaveLength(1);
    expect(model.themePrimaryColor).toBe('#123456');
  });
});
