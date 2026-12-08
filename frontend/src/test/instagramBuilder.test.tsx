// T017 (feature 011): "Métodos de pontuar" step with the Instagram actions — fields per action,
// "Diária" hidden (fixed line) on 2/53/54/55, the profile normalized on blur, the 1–5 pills of 55,
// the counts of the task and no verification choice at all.
import { useState } from 'react';
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import EntriesStep from '../Pages/CampaignBuilderPage/steps/EntriesStep';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import type { EntryMethodFormItem } from '../types/campaignEntry';

// react-i18next: t() returns the key, plus `(count=N)` when a count is given.
vi.mock('react-i18next', () => {
  const t = (key: string, options?: { count?: number }): string =>
    (typeof options?.count === 'number' ? `${key}(count=${options.count})` : key);
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const T = ENTRY_ACTION_TYPE;

const item = (entryType: number, overrides: Partial<EntryMethodFormItem> = {}): EntryMethodFormItem => ({
  key: 'a',
  entryType,
  title: 'Tarefa',
  entries: 2,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  targetUrl: '',
  entryLabel: '',
  instructions: '',
  minMentions: entryType === T.INSTAGRAM_TAG_FRIENDS ? 2 : null,
  ...overrides,
});

let latest: EntryMethodFormItem[] = [];

const Harness = ({ initial, campaignId }: { initial: EntryMethodFormItem[]; campaignId?: number }) => {
  const [items, setItems] = useState<EntryMethodFormItem[]>(initial);
  latest = items;
  return (
    <MemoryRouter>
      <ConfirmProvider>
        <EntriesStep
          items={items}
          onChange={setItems}
          campaign={campaignId ? { title: 'C', endTime: '', timezone: '', campaignId } : undefined}
        />
      </ConfirmProvider>
    </MemoryRouter>
  );
};

const openForm = async (user: ReturnType<typeof userEvent.setup>) => {
  await user.click(screen.getByRole('button', { name: 'campaignBuilder.entries.editNamed' }));
};

describe('EntriesStep — Instagram actions', () => {
  beforeEach(() => {
    latest = [];
  });

  it.each([T.INSTAGRAM_FOLLOW, T.INSTAGRAM_LIKE, T.INSTAGRAM_COMMENT, T.INSTAGRAM_TAG_FRIENDS])(
    'type %i: "Diária" is not rendered; the fixed line "Uma vez por participante" explains why',
    async (type) => {
      const user = userEvent.setup();
      render(<Harness initial={[item(type)]} />);
      await openForm(user);

      expect(screen.queryByRole('checkbox', { name: /campaignBuilder\.entries\.fields\.daily/ })).not.toBeInTheDocument();
      expect(screen.getByText('campaignBuilder.entries.fields.onceOnly')).toBeInTheDocument();
      expect(screen.getByText(/campaignBuilder\.entries\.fields\.onceOnlyReason\./)).toBeInTheDocument();
      // "Obrigatória" works in every Instagram action.
      expect(screen.getByRole('checkbox', { name: /campaignBuilder\.entries\.fields\.mandatory/ })).toBeEnabled();
    },
  );

  it.each([T.INSTAGRAM_VISIT_PROFILE, T.INSTAGRAM_SHARE, T.INSTAGRAM_PUBLISH_POST])(
    'type %i: shows the "Diária" checkbox',
    async (type) => {
      const user = userEvent.setup();
      render(<Harness initial={[item(type)]} />);
      await openForm(user);

      expect(screen.getByRole('checkbox', { name: /campaignBuilder\.entries\.fields\.daily/ })).toBeInTheDocument();
      expect(screen.queryByText('campaignBuilder.entries.fields.onceOnly')).not.toBeInTheDocument();
    },
  );

  it('follow (2) and visit (52): the required profile field', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item(T.INSTAGRAM_FOLLOW)]} />);
    await openForm(user);
    expect(screen.getByLabelText(/campaignBuilder\.entries\.fields\.igProfile/)).toBeRequired();
  });

  it('57: hashtags + mention in "O que o post precisa ter" and the instructions', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item(T.INSTAGRAM_PUBLISH_POST)]} />);
    await openForm(user);

    expect(screen.getByRole('group', { name: 'campaignBuilder.entries.fields.igPostRequirements' })).toBeInTheDocument();
    const hashtags = screen.getByLabelText(/campaignBuilder\.entries\.fields\.igHashtags/);
    await user.type(hashtags, 'suamarca  promo');
    await user.tab();
    expect(latest[0].entryLabel).toBe('#suamarca #promo');
    expect(screen.getByLabelText(/campaignBuilder\.entries\.fields\.igInstructions/)).toBeInTheDocument();
  });

  it('normalizes the profile on blur to @marca and shows the recognized line with the link in a new tab', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item(T.INSTAGRAM_FOLLOW)]} />);
    await openForm(user);

    const profile = screen.getByLabelText(/campaignBuilder\.entries\.fields\.igProfile/);
    await user.type(profile, 'https://instagram.com/Marca/?hl=pt');
    await user.tab();

    expect(latest[0].targetUrl).toBe('@marca');
    const open = screen.getByRole('link', { name: /campaignBuilder\.entries\.fields\.igOpenProfile/ });
    expect(open).toHaveAttribute('href', 'https://www.instagram.com/marca/');
    expect(open).toHaveAttribute('target', '_blank');
    expect(open).toHaveAttribute('rel', 'noopener noreferrer');
    expect(open).toHaveAccessibleName(/campaignBuilder\.entries\.fields\.opensNewTab/);
  });

  it('flags a post link in the profile field on blur', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item(T.INSTAGRAM_FOLLOW)]} />);
    await openForm(user);

    const profile = screen.getByLabelText(/campaignBuilder\.entries\.fields\.igProfile/);
    await user.type(profile, 'https://www.instagram.com/p/C1a2B3c4D5e/');
    await user.tab();
    expect(profile).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByText('campaignBuilder.entries.errors.igProfileIsPost')).toBeInTheDocument();
  });

  it('tag friends (55): 5 pills in a fieldset, 2 by default', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item(T.INSTAGRAM_TAG_FRIENDS)]} />);
    await openForm(user);

    const group = screen.getByRole('group', { name: 'campaignBuilder.entries.fields.igMinMentions' });
    const pills = within(group).getAllByRole('radio');
    expect(pills).toHaveLength(5);
    expect(within(group).getByRole('radio', { name: '2' })).toBeChecked();
    await user.click(within(group).getByRole('radio', { name: '4' }));
    expect(latest[0].minMentions).toBe(4);
  });

  it('shows the target and the counts of a saved task (pending links to "Envios")', () => {
    render(
      <Harness
        campaignId={12}
        initial={[item(T.INSTAGRAM_FOLLOW, {
          entryId: 7, targetUrl: '@marca', stats: { approved: 12, pending: 3, rejected: 1 },
        })]}
      />,
    );

    expect(document.getElementById('entry-a-summary')).toHaveTextContent('@marca');
    const stats = document.getElementById('entry-a-stats') as HTMLElement;
    expect(stats).toHaveTextContent('campaignBuilder.entries.stats.approved');
    expect(stats).toHaveTextContent('campaignBuilder.entries.stats.rejected');
    expect(within(stats).getByRole('link', { name: /campaignBuilder\.entries\.stats\.pending/ }))
      .toHaveAttribute('href', '/campaigns/12/participants?tab=envios');
  });

  it('omits zero counts: {0, 1, 1} shows only "1 pendente · 1 recusado", without a leading "·"', () => {
    render(
      <Harness
        initial={[item(T.INSTAGRAM_FOLLOW, {
          entryId: 7, targetUrl: '@marca', stats: { approved: 0, pending: 1, rejected: 1 },
        })]}
      />,
    );

    const stats = document.getElementById('entry-a-stats') as HTMLElement;
    expect(stats).not.toHaveTextContent('campaignBuilder.entries.stats.approved');
    expect(stats).toHaveTextContent('campaignBuilder.entries.stats.pending(count=1)');
    expect(stats).toHaveTextContent('campaignBuilder.entries.stats.rejected(count=1)');
    expect(stats.textContent?.trim().startsWith('·')).toBe(false);
    expect(within(stats).getAllByText('·')).toHaveLength(1);
  });

  it('shows only the completed count of an Instagram task (no pending/rejected, no "·")', () => {
    render(
      <Harness
        campaignId={12}
        initial={[item(T.INSTAGRAM_PUBLISH_POST, {
          entryId: 7, entryLabel: '#marca', stats: { approved: 5, pending: 0, rejected: 0 },
        })]}
      />,
    );

    const stats = document.getElementById('entry-a-stats') as HTMLElement;
    expect(stats).toHaveTextContent('campaignBuilder.entries.stats.approved(count=5)');
    expect(stats).not.toHaveTextContent('campaignBuilder.entries.stats.pending');
    expect(within(stats).queryByText('·')).not.toBeInTheDocument();
    expect(within(stats).queryByRole('link')).not.toBeInTheDocument();
  });

  it('hides the counts line when every count is zero', () => {
    render(
      <Harness
        initial={[item(T.INSTAGRAM_FOLLOW, {
          entryId: 7, targetUrl: '@marca', stats: { approved: 0, pending: 0, rejected: 0 },
        })]}
      />,
    );
    expect(document.getElementById('entry-a-stats')).toBeNull();
  });
});

describe('EntriesStep — Instagram actions have no verification choice', () => {
  /** Keys / words of the removed "Como conferir" (Confiança × Comprovante) and of the moderation notes. */
  const FORBIDDEN = /instagram\.verification|summaryIgTrust|summaryIgProof|mandatoryProofNote|moderationNote|moderationLink|Como conferir|Confiança|Comprovante/;

  it.each([
    T.INSTAGRAM_FOLLOW, T.INSTAGRAM_VISIT_PROFILE, T.INSTAGRAM_LIKE, T.INSTAGRAM_COMMENT,
    T.INSTAGRAM_TAG_FRIENDS, T.INSTAGRAM_SHARE, T.INSTAGRAM_PUBLISH_POST,
  ])('type %i: no "Como conferir" / Confiança / Comprovante text, no mode radios, nothing about moderation', async (type) => {
    const user = userEvent.setup();
    render(
      <Harness
        campaignId={12}
        initial={[item(type, {
          entryId: 7,
          targetUrl: type === T.INSTAGRAM_PUBLISH_POST ? '@marca' : '',
          entryLabel: type === T.INSTAGRAM_PUBLISH_POST ? '#marca' : '',
          mandatory: true,
        })]}
      />,
    );
    // Collapsed summary first, then the open form.
    expect(document.body.textContent ?? '').not.toMatch(FORBIDDEN);
    await openForm(user);

    expect(document.body.textContent ?? '').not.toMatch(FORBIDDEN);
    // The only radios of an Instagram task are the 1–5 friends pills of 55.
    const radios = screen.queryAllByRole('radio');
    expect(radios).toHaveLength(type === T.INSTAGRAM_TAG_FRIENDS ? 5 : 0);
    expect(screen.queryByRole('link', { name: /participants\?tab=envios/ })).not.toBeInTheDocument();
    expect(document.querySelector('a[href*="tab=envios"]')).toBeNull();
  });
});
