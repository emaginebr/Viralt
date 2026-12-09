// Feature 012: compact campaign page (docs/design/campaign-page-layout.md). Band by the container,
// fixed DOM order, hero ("Ver mais", prize teaser, video in a modal), tasks (4 + "Ver todas",
// "Concluídas (N)", everything done), the mobile bar, prizes/ranking limits, closed/paused/scheduled
// states and the builder preview.
import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { MockInstance } from 'vitest';
import CampaignPageView, { type CampaignPageViewProps } from '../Components/CampaignPageView';
import PrizeListItem from '../Components/PrizeListItem';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import {
  isCampaignEnded, type EntryMethodStateName, type EntryMethodStateResult,
} from '../Services/entryMethodState';
import type { LeaderboardEntry, PublicWinner } from '../Services/publicService';
import type { CampaignInfo } from '../types/campaign';
import type { EntryMethodData } from '../types/campaignEntry';
import type { PrizeInfo } from '../types/prize';

// react-i18next: t() returns the key, with its options in parentheses.
vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string => {
    const parts = Object.entries(options ?? {})
      .filter(([name]) => name !== 'defaultValue')
      .map(([name, value]) => `${name}=${String(value)}`);
    return parts.length > 0 ? `${key}(${parts.join(',')})` : key;
  };
  return { useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }) };
});

const T = ENTRY_ACTION_TYPE;
const DAY_MS = 86_400_000;
/** UTC `timestamp without time zone` (as the API sends it). */
const utc = (offsetMs: number): string => new Date(Date.now() + offsetMs).toISOString().replace('Z', '');

const baseCampaign = (overrides: Partial<CampaignInfo> = {}): CampaignInfo => ({
  campaignId: 1, slug: 'layout12', title: 'Mega Sorteio', description: 'Participe!', startTime: null,
  endTime: utc(20 * DAY_MS), status: 2, isPublished: true, requireEmailVerification: false, emailRequired: true,
  nameRequired: true, phoneRequired: false, totalParticipants: 1284, termsUrl: 'https://example.com/terms',
  youtubeUrl: '', topImage: '', topImageUrl: null, bgImage: '', bgImageUrl: null, timezone: 'America/Sao_Paulo',
  ...overrides,
} as unknown as CampaignInfo);

const task = (entryMethodId: number, overrides: Partial<EntryMethodData> = {}): EntryMethodData => ({
  entryMethodId,
  title: `Tarefa ${entryMethodId}`,
  description: null,
  points: 2,
  entryType: T.VISIT_PAGE,
  icon: null,
  url: `https://example.com/${entryMethodId}`,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  sortOrder: entryMethodId,
  ...overrides,
});

const NINE_TASKS: EntryMethodData[] = Array.from({ length: 9 }, (_, index) => task(index + 1));

const prize = (index: number, overrides: Partial<PrizeInfo> = {}): PrizeInfo => ({
  prizeId: index,
  campaignId: 1,
  title: `Prêmio ${index}`,
  description: `Descrição ${index}`,
  image: null,
  imageUrl: null,
  quantity: index,
  prizeType: 0,
  couponCode: null,
  sortOrder: index,
  minEntriesRequired: null,
  ...overrides,
} as PrizeInfo);

const FIVE_PRIZES = [1, 2, 3, 4, 5].map((index) => prize(index));

const LEADERBOARD: LeaderboardEntry[] = Array.from({ length: 10 }, (_, index) => ({
  clientId: 100 + index, name: `Pessoa ${index + 1}`, totalEntries: 20 - index, position: index + 1,
}));

const states = (entries: Record<number, EntryMethodStateName>): Map<number, EntryMethodStateResult> =>
  new Map(Object.entries(entries).map(([entryId, state]) => [Number(entryId), { state, pointsMissing: 0 }]));

const renderView = (props: Partial<CampaignPageViewProps> = {}) => render(
  <CampaignPageView
    mode="live"
    campaign={baseCampaign()}
    prizes={FIVE_PRIZES}
    entryMethods={NINE_TASKS}
    entryStates={new Map()}
    participant={{ registered: false, totalPoints: 0, completedCount: 0, referralLink: null }}
    leaderboard={LEADERBOARD}
    pendingMandatory={false}
    campaignOpen
    {...props}
  />,
);

const registeredParticipant = (overrides: Partial<CampaignPageViewProps['participant']> = {}) => ({
  registered: true, totalPoints: 12, completedCount: 2, referralLink: 'https://viralt.app/c/layout12?ref=abc', ...overrides,
});

/** Sets the width measured by `useContainerWidth` (jsdom has no layout). */
const mockContainerWidth = (width: number): MockInstance =>
  vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockReturnValue({
    width, height: 0, top: 0, left: 0, right: width, bottom: 0, x: 0, y: 0, toJSON: () => ({}),
  } as DOMRect);

/** Controllable IntersectionObserver: `fire()` reports the anchor card position. */
const mockIntersectionObserver = () => {
  const callbacks: IntersectionObserverCallback[] = [];
  const constructed = vi.fn();
  class Observer {
    constructor(callback: IntersectionObserverCallback) {
      constructed();
      callbacks.push(callback);
    }
    observe(): void {}
    unobserve(): void {}
    disconnect(): void {}
    takeRecords(): IntersectionObserverEntry[] { return []; }
  }
  vi.stubGlobal('IntersectionObserver', Observer);
  const fire = (isIntersecting: boolean, top: number): void => {
    act(() => {
      callbacks.forEach((callback) => callback(
        [{ isIntersecting, boundingClientRect: { top } as DOMRectReadOnly } as IntersectionObserverEntry],
        {} as IntersectionObserver,
      ));
    });
  };
  return { constructed, fire };
};

const tasksSection = (): HTMLElement =>
  screen.getByRole('heading', { level: 2, name: 'public.actions_title' }).closest('section') as HTMLElement;

const prizesSection = (): HTMLElement =>
  screen.getByRole('heading', { level: 2, name: 'public.prizes_title' }).closest('section') as HTMLElement;

const follows = (first: Element, second: Element): boolean =>
  !!(first.compareDocumentPosition(second) & Node.DOCUMENT_POSITION_FOLLOWING);

afterEach(() => {
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

describe('layout: band and DOM order', () => {
  it('one DOM order: hero → registration → tasks → prizes → ranking → terms → bar', () => {
    const { container } = renderView();
    const sequence = [
      screen.getByRole('heading', { level: 1, name: 'Mega Sorteio' }),
      screen.getByRole('heading', { level: 2, name: 'public.join_title' }),
      screen.getByRole('heading', { level: 2, name: 'public.actions_title' }),
      screen.getByRole('heading', { level: 2, name: 'public.prizes_title' }),
      screen.getByRole('heading', { level: 2, name: 'public.leaderboard_title' }),
      screen.getByRole('heading', { level: 2, name: 'public.terms' }),
      screen.getByTestId('sticky-bar'),
    ];
    sequence.slice(1).forEach((node, index) => expect(follows(sequence[index], node)).toBe(true));

    // Prizes, ranking and terms live in the side column (an <aside>), after the main column.
    const aside = screen.getByRole('complementary', { name: 'public.aside_label' });
    expect(within(aside).getByRole('heading', { name: 'public.prizes_title' })).toBeInTheDocument();
    expect(within(aside).getByRole('heading', { name: 'public.terms' })).toBeInTheDocument();
    expect(follows(tasksSection(), aside)).toBe(true);

    // Container queries only, no reordering.
    const page = container.querySelector('.\\@container\\/page') as HTMLElement;
    expect(page).toHaveAttribute('data-page-band', 'compact');
    expect(container.querySelector('[class*="order-"]:not([class*="border-"])')).toBeNull();
  });

  it('two columns from 896 px of container (split-wide from 1024 px)', () => {
    mockContainerWidth(1104);
    const { container } = renderView();
    expect(container.querySelector('[data-page-band]')).toHaveAttribute('data-page-band', 'split-wide');
  });

  it('band split between 896 and 1023 px', () => {
    mockContainerWidth(960);
    const { container } = renderView();
    expect(container.querySelector('[data-page-band]')).toHaveAttribute('data-page-band', 'split');
  });
});

describe('US1: visitor', () => {
  it('description: "Ver mais" only when the 3 lines cut the text', async () => {
    const user = userEvent.setup();
    const { unmount } = renderView();
    expect(screen.queryByRole('button', { name: /public\.description_more/ })).not.toBeInTheDocument();
    unmount();

    vi.spyOn(Element.prototype, 'scrollHeight', 'get').mockReturnValue(120);
    vi.spyOn(Element.prototype, 'clientHeight', 'get').mockReturnValue(60);
    renderView({ campaign: baseCampaign({ description: 'Linha 1\nLinha 2\nLinha 3\nLinha 4\nLinha 5' }) });

    const more = screen.getByRole('button', { name: /public\.description_more/ });
    expect(more).toHaveAttribute('aria-expanded', 'false');
    expect(more).toHaveAttribute('aria-controls', 'campaign-description');
    expect(document.getElementById('campaign-description')).toHaveClass('line-clamp-3', 'whitespace-pre-line');

    await user.click(more);
    expect(more).toHaveAttribute('aria-expanded', 'true');
    expect(more).toHaveTextContent('public.description_less');
    expect(document.getElementById('campaign-description')).not.toHaveClass('line-clamp-3');
  });

  it('prize teaser (one column): "1º prêmio" + "e mais N", moves the focus to #prizes', async () => {
    const user = userEvent.setup();
    renderView();

    const teaser = screen.getByRole('link', { name: /public\.prize_teaser\(title=Prêmio 1\)/ });
    expect(teaser).toHaveAttribute('href', '#prizes');
    expect(teaser).toHaveTextContent('public.prize_teaser_more(count=4)');
    await user.click(teaser);

    expect(prizesSection()).toHaveAttribute('id', 'prizes');
    expect(prizesSection()).toHaveAttribute('tabindex', '-1');
    expect(prizesSection()).toHaveFocus();
  });

  it('no prize teaser in two columns, nor without prizes', () => {
    mockContainerWidth(1104);
    const { unmount } = renderView();
    expect(screen.queryByRole('link', { name: /public\.prize_teaser/ })).not.toBeInTheDocument();
    unmount();
    vi.restoreAllMocks();
    renderView({ prizes: [] });
    expect(screen.queryByRole('link', { name: /public\.prize_teaser/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'public.prizes_title' })).not.toBeInTheDocument();
  });

  it('video: "Assistir ao vídeo" opens a modal; the iframe exists only while open; Esc closes it', async () => {
    const user = userEvent.setup();
    const { container } = renderView({ campaign: baseCampaign({ youtubeUrl: 'https://www.youtube.com/watch?v=dQw4w9WgXcQ' }) });
    expect(document.querySelector('iframe')).toBeNull();
    expect(container.querySelector('.aspect-video')).toBeNull();

    const button = screen.getByRole('button', { name: 'public.watch_video' });
    await user.click(button);
    const dialog = await screen.findByRole('dialog', { name: 'public.video_title' });
    expect(within(dialog).getByTitle('public.video_title')).toHaveAttribute('src', 'https://www.youtube.com/embed/dQw4w9WgXcQ');

    await user.keyboard('{Escape}');
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(document.querySelector('iframe')).toBeNull();
    await waitFor(() => expect(button).toHaveFocus());
  });

  it('countdown in the hero with the participants', () => {
    renderView();
    const hero = screen.getByRole('heading', { level: 1 }).closest('section') as HTMLElement;
    expect(within(hero).getByRole('heading', { level: 2, name: 'public.ends_in' })).toBeInTheDocument();
    expect(within(hero).getByText('public.participants_suffix')).toBeInTheDocument();
  });

  it('tasks: 4 rows without action, "Ver todas as 9 tarefas" expands in place keeping the focus', async () => {
    const user = userEvent.setup();
    renderView();
    const section = tasksSection();

    expect(within(section).getAllByRole('article')).toHaveLength(4);
    const summary = within(section).getByRole('link', { name: 'public.tasks_join_link' }).closest('p') as HTMLElement;
    expect(summary).toHaveTextContent('public.tasks_count(count=9) · public.tasks_join_link');
    // The rows have no action and no disclosure: the only button is "Ver todas".
    const buttons = within(section).getAllByRole('button');
    expect(buttons).toHaveLength(1);
    const more = buttons[0];
    expect(more).toHaveTextContent('public.tasks_show_all(count=9)');
    expect(more).toHaveAttribute('aria-expanded', 'false');
    expect(more).toHaveAttribute('aria-controls', 'task-list');

    await user.click(more);
    expect(within(section).getAllByRole('article')).toHaveLength(9);
    expect(more).toHaveTextContent('public.show_less');
    expect(more).toHaveAttribute('aria-expanded', 'true');
    expect(more).toHaveFocus();
  });

  it('4 tasks or fewer: no "Ver todas"', () => {
    renderView({ entryMethods: NINE_TASKS.slice(0, 4) });
    expect(within(tasksSection()).queryAllByRole('button')).toHaveLength(0);
  });

  it('"inscreva-se para liberar" takes the focus to the first field of the form', async () => {
    const user = userEvent.setup();
    renderView();
    await user.click(screen.getByRole('link', { name: 'public.tasks_join_link' }));
    expect(screen.getByLabelText(/^public\.name_label/)).toHaveFocus();
  });

  it('mobile bar: hidden while the form is on screen or below; "Participar agora" focuses the first field', async () => {
    const user = userEvent.setup();
    const observer = mockIntersectionObserver();
    renderView();

    const bar = screen.getByTestId('sticky-bar');
    expect(bar).not.toBeVisible();
    expect(bar).toHaveClass('sticky', 'bottom-0', '@4xl/page:hidden');
    expect(bar).not.toHaveClass('fixed');

    observer.fire(true, 120);
    expect(bar).not.toBeVisible();
    observer.fire(false, 900);
    expect(bar).not.toBeVisible();
    observer.fire(false, -400);
    expect(bar).toBeVisible();

    await user.click(within(bar).getByRole('button', { name: 'public.sticky_join' }));
    expect(screen.getByLabelText(/^public\.name_label/)).toHaveFocus();
  });
});

describe('US2: registered participant', () => {
  it('progress card: points, "N de M", share buttons without a referral task; nothing open on load', async () => {
    const user = userEvent.setup();
    const onCopyLink = vi.fn();
    const entries = [task(1), task(2, { entryType: T.BONUS_FORM_FIELD, url: null, entryLabel: 'Pergunta?' })];
    renderView({ participant: registeredParticipant({ completedCount: 1 }), entryMethods: entries, onCopyLink });

    const card = screen.getByRole('heading', { level: 2, name: 'public.success_title' });
    expect(card).toHaveAttribute('tabindex', '-1');
    const section = card.closest('section') as HTMLElement;
    expect(within(section).getByText('public.points_value(count=12)')).toBeInTheDocument();
    expect(within(section).getByText('public.progress_tasks(done=1,total=2)')).toBeInTheDocument();
    expect(section.querySelector('.bg-brand-gradient')?.parentElement).toHaveAttribute('aria-hidden', 'true');

    await user.click(within(section).getByRole('button', { name: 'public.copy_referral_link' }));
    expect(onCopyLink).toHaveBeenCalledWith('https://viralt.app/c/layout12?ref=abc');
    expect(within(section).getByRole('link', { name: /public\.share_whatsapp/ })).toHaveAttribute('href', expect.stringContaining('wa.me'));
    expect(within(section).queryByRole('textbox')).not.toBeInTheDocument();

    within(tasksSection()).getAllByRole('button', { expanded: false }).forEach((button) => {
      expect(button).toHaveAttribute('aria-expanded', 'false');
    });
    expect(within(tasksSection()).queryAllByRole('button', { expanded: true })).toHaveLength(0);
  });

  it('with a referral task the share buttons stay in its card', () => {
    const entries = [task(1), task(2, { entryType: T.REFER_A_FRIEND, url: null })];
    renderView({ participant: registeredParticipant(), entryMethods: entries });
    const section = screen.getByRole('heading', { name: 'public.success_title' }).closest('section') as HTMLElement;
    expect(within(section).queryByRole('button', { name: 'public.copy_referral_link' })).not.toBeInTheDocument();
  });

  it('link tasks keep the action on the row for a registered participant', () => {
    renderView({ participant: registeredParticipant(), entryMethods: [task(1)] });
    expect(within(tasksSection()).getByRole('button', { name: /^entryActions\.visitPage\.cta/ })).toBeInTheDocument();
  });

  it('3+ done tasks (not daily) go to the closed "Concluídas (N)" group at the end', async () => {
    const user = userEvent.setup();
    const entries = [task(1), task(2), task(3), task(4, { daily: true }), task(5)];
    renderView({
      participant: registeredParticipant({ completedCount: 4 }),
      entryMethods: entries,
      entryStates: states({ 1: 'done', 2: 'done', 3: 'done', 4: 'doneToday', 5: 'available' }),
    });
    const section = tasksSection();

    // Main list: the daily task done today stays in place, plus the available one.
    expect(within(section).getAllByRole('article').map((node) => node.textContent))
      .toEqual([expect.stringContaining('Tarefa 4'), expect.stringContaining('Tarefa 5')]);
    const group = within(section).getByRole('button', { name: /public\.tasks_done_collapsed\(count=3\)/ });
    expect(group).toHaveAttribute('aria-expanded', 'false');
    expect(follows(within(section).getAllByRole('article')[1], group)).toBe(true);

    await user.click(group);
    expect(group).toHaveAttribute('aria-expanded', 'true');
    expect(within(section).getAllByRole('article')).toHaveLength(5);
  });

  it('2 done tasks stay in the list', () => {
    renderView({
      participant: registeredParticipant(),
      entryMethods: [task(1), task(2), task(3)],
      entryStates: states({ 1: 'done', 2: 'done' }),
    });
    expect(within(tasksSection()).getAllByRole('article')).toHaveLength(3);
    expect(screen.queryByRole('button', { name: /public\.tasks_done_collapsed/ })).not.toBeInTheDocument();
  });

  it('everything done: "Você concluiu todas as tarefas!", the list behind one button and no bar', async () => {
    const user = userEvent.setup();
    const entries = [task(1), task(2, { daily: true }), task(3, { entryType: T.REFER_A_FRIEND, url: null })];
    renderView({
      participant: registeredParticipant({ completedCount: 3 }),
      entryMethods: entries,
      entryStates: states({ 1: 'done', 2: 'doneToday', 3: 'referralCapped' }),
    });

    expect(screen.getByRole('heading', { level: 2, name: 'public.all_done_title' })).toBeInTheDocument();
    expect(screen.getByText('public.all_done_daily')).toBeInTheDocument();
    // Share buttons always when everything is done (even with a referral task).
    expect(screen.getByRole('button', { name: 'public.copy_referral_link' })).toBeInTheDocument();
    const toggle = screen.getByRole('button', { name: /public\.tasks_done_group\(count=3\)/ });
    expect(toggle).toHaveAttribute('aria-expanded', 'false');
    expect(within(tasksSection()).queryAllByRole('article')).toHaveLength(0);
    expect(screen.queryByTestId('sticky-bar')).not.toBeInTheDocument();

    await user.click(toggle);
    expect(within(tasksSection()).getAllByRole('article')).toHaveLength(3);
  });

  it('mobile bar: progress region and "Próxima tarefa" opens the mandatory task first and focuses it', async () => {
    const user = userEvent.setup();
    const observer = mockIntersectionObserver();
    const entries = [
      task(1),
      task(2, { entryType: T.BONUS_FORM_FIELD, url: null, entryLabel: 'Pergunta?', mandatory: true, title: 'Obrigatória' }),
      task(3),
    ];
    renderView({
      participant: registeredParticipant({ completedCount: 0, totalPoints: 0 }),
      entryMethods: entries,
      entryStates: states({ 1: 'waitingMandatory', 2: 'available', 3: 'waitingMandatory' }),
      pendingMandatory: true,
    });

    const bar = screen.getByTestId('sticky-bar');
    expect(bar).not.toBeVisible();
    observer.fire(false, -300);
    const region = within(bar).getByRole('region', { name: 'public.sticky_progress_label' });
    expect(region).toHaveTextContent('public.points_value(count=0)');
    expect(region).toHaveTextContent('public.sticky_tasks(done=0,total=3)');
    expect(region.querySelector('.bg-brand-gradient')?.parentElement).toHaveAttribute('aria-hidden', 'true');

    const scrollSpy = vi.spyOn(Element.prototype, 'scrollIntoView');
    await user.click(within(region).getByRole('button', { name: 'public.next_task' }));

    const target = screen.getByRole('button', { name: /^Obrigatória/ });
    expect(target).toHaveAttribute('aria-expanded', 'true');
    expect(target).toHaveFocus();
    expect(scrollSpy).toHaveBeenCalledWith(expect.objectContaining({ block: 'start' }));
  });

  it('"Próxima tarefa" scrolls instantly when the user asks for less motion', async () => {
    const user = userEvent.setup();
    const observer = mockIntersectionObserver();
    vi.spyOn(window, 'matchMedia').mockImplementation((query: string) => ({
      matches: query.includes('reduce'), media: query, onchange: null, addListener: (): void => undefined,
      removeListener: (): void => undefined, addEventListener: (): void => undefined,
      removeEventListener: (): void => undefined, dispatchEvent: (): boolean => false,
    }) as MediaQueryList);
    renderView({ participant: registeredParticipant({ completedCount: 0 }), entryMethods: [task(1), task(2)] });
    observer.fire(false, -300);

    const scrollSpy = vi.spyOn(Element.prototype, 'scrollIntoView');
    await user.click(screen.getByRole('button', { name: 'public.next_task' }));
    expect(scrollSpy).toHaveBeenCalledWith(expect.objectContaining({ behavior: 'auto' }));
    // A link task is not expandable: the focus goes to its action on the row.
    expect(screen.getByRole('button', { name: /^entryActions\.visitPage\.cta.*Tarefa 1/ })).toHaveFocus();
  });
});

describe('US3: prizes, ranking and terms', () => {
  it('PrizeListItem: thumbnail or trophy, position, name, one detail line and the full description in title', () => {
    render(
      <ol>
        <PrizeListItem prize={prize(1, { imageUrl: 'https://cdn.example/p.png', quantity: 2 })} position={1} highlight />
        <PrizeListItem prize={prize(2, { minEntriesRequired: 10 })} position={2} />
      </ol>,
    );
    const [first, second] = screen.getAllByRole('listitem');

    expect(first).toHaveClass('brand-edge');
    expect(first.querySelector('img')).toHaveAttribute('alt', '');
    expect(first).toHaveAttribute('title', 'Descrição 1');
    expect(within(first).getByText('prize.position(position=1)')).toBeInTheDocument();
    expect(within(first).getByRole('heading', { level: 3, name: 'Prêmio 1' })).toHaveClass('line-clamp-2');
    expect(within(first).getByText('prize.quantity(count=2) · Descrição 1')).toHaveClass('line-clamp-1');

    expect(second).not.toHaveClass('brand-edge');
    expect(second.querySelector('img')).toBeNull();
    expect(second.querySelector('[aria-hidden="true"] svg')).not.toBeNull();
    // The minimum of points takes the place of the description.
    expect(within(second).getByText('prize.quantity(count=2) · prize.min_points(count=10)')).toBeInTheDocument();
  });

  it('one column: 3 prizes and "Ver todos os 5 prêmios"; summary of prizes and units', async () => {
    const user = userEvent.setup();
    renderView();
    const section = prizesSection();

    expect(within(section).getByText(
      'public.prizes_summary(prizes=public.prizes_count(count=5),units=public.units_count(count=15))',
    )).toBeInTheDocument();
    expect(within(section).getAllByRole('listitem')).toHaveLength(3);
    const more = within(section).getByRole('button', { name: /public\.prizes_show_all\(count=5\)/ });
    expect(more).toHaveAttribute('aria-controls', 'prizes-list');
    await user.click(more);
    expect(within(section).getAllByRole('listitem')).toHaveLength(5);
    expect(more).toHaveTextContent('public.show_less');
    await user.click(more);
    expect(within(section).getAllByRole('listitem')).toHaveLength(3);
  });

  it('two columns: the 5 prizes and 5 ranking rows', () => {
    mockContainerWidth(1104);
    renderView();
    expect(within(prizesSection()).getAllByRole('listitem')).toHaveLength(5);
    expect(within(prizesSection()).queryByRole('button')).not.toBeInTheDocument();
    const ranking = screen.getByRole('heading', { name: 'public.leaderboard_title' }).closest('section') as HTMLElement;
    expect(within(ranking).getAllByRole('listitem')).toHaveLength(5);
    expect(within(ranking).getByRole('button', { name: /leaderboard\.show_more\(count=10\)/ })).toBeInTheDocument();
  });

  it('ranking: 3 rows, "Ver os 10 primeiros"; the participant beyond the cut in an extra row "(você)"', async () => {
    const user = userEvent.setup();
    renderView({ participant: registeredParticipant(), currentClientId: 106 });
    const ranking = screen.getByRole('heading', { name: 'public.leaderboard_title' }).closest('section') as HTMLElement;
    const list = within(ranking).getByRole('list');

    expect(list.tagName).toBe('OL');
    const rows = within(list).getAllByRole('listitem');
    expect(rows).toHaveLength(4);
    expect(rows[3]).toHaveTextContent('Pessoa 7');
    expect(rows[3]).toHaveTextContent('leaderboard.you_suffix');
    expect(rows[3]).toHaveClass('bg-accent-subtle');
    expect(list.querySelector('li[aria-hidden="true"]')).toHaveTextContent('…');
    expect(within(rows[0]).getByText('leaderboard.points')).toHaveClass('sr-only');

    await user.click(within(ranking).getByRole('button', { name: /leaderboard\.show_more\(count=10\)/ }));
    expect(within(list).getAllByRole('listitem')).toHaveLength(10);
    expect(list.querySelector('li[aria-hidden="true"]')).toBeNull();
  });

  it('a visitor is never marked "(você)"', () => {
    renderView({ currentClientId: 100 });
    expect(screen.queryByText('leaderboard.you_suffix')).not.toBeInTheDocument();
  });

  it('terms: one line with "Ler regulamento" in a new tab', () => {
    renderView();
    const link = screen.getByRole('link', { name: /public\.terms_read/ });
    expect(link).toHaveAttribute('target', '_blank');
    expect(link).toHaveAccessibleName(/shared\.opensNewTab/);
    expect(link).toHaveClass('min-h-11');
  });
});

describe('US4: ended, paused and scheduled', () => {
  const ended = baseCampaign({ status: 3, endTime: utc(-2 * DAY_MS) });

  it('ended, visitor: "Inscrições encerradas" with the date, no tasks, no form, no bar', () => {
    renderView({ campaign: ended, campaignOpen: false });

    expect(screen.getByRole('heading', { level: 2, name: 'public.closed_title' })).toBeInTheDocument();
    expect(screen.getByText(/^public\.closed_text\(date=.+\)$/)).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'public.join_title' })).not.toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'public.actions_title' })).not.toBeInTheDocument();
    expect(screen.queryByTestId('sticky-bar')).not.toBeInTheDocument();
    // Hero: "Encerrada em {data}" in place of the countdown.
    expect(screen.getByRole('heading', { level: 2, name: /^public\.ended_on\(date=/ })).toBeInTheDocument();
  });

  it('ended, registered: final points and the tasks behind "Ver tarefas (N)"', async () => {
    const user = userEvent.setup();
    renderView({
      campaign: ended,
      campaignOpen: false,
      participant: registeredParticipant(),
      entryStates: new Map(NINE_TASKS.map((entry) => [entry.entryMethodId, { state: 'closed' as const, pointsMissing: 0 }])),
    });

    expect(screen.getByText('public.final_points_label')).toBeInTheDocument();
    expect(screen.getByText('public.points_value(count=12)')).toBeInTheDocument();
    const toggle = screen.getByRole('button', { name: /public\.tasks_view_closed\(count=9\)/ });
    expect(toggle).toHaveAttribute('aria-expanded', 'false');
    expect(within(tasksSection()).queryAllByRole('article')).toHaveLength(0);
    await user.click(toggle);
    expect(within(tasksSection()).getAllByRole('article')).toHaveLength(9);
    expect(screen.queryByTestId('sticky-bar')).not.toBeInTheDocument();
  });

  const WINNERS: PublicWinner[] = Array.from({ length: 4 }, (_, index): PublicWinner => ({
    winnerId: index + 1, clientId: 100 + index, name: `Ganhador ${index + 1}`, prizeId: index + 1,
    prizeTitle: `Prêmio ${index + 1}`, selectedAt: null as string | null,
  }));

  it('ended with winners: "Ganhadores" in place of the ranking, compact list with the prize, "(você)"', async () => {
    const user = userEvent.setup();
    renderView({ campaign: ended, campaignOpen: false, winners: WINNERS, participant: registeredParticipant(), currentClientId: 103 });

    expect(screen.queryByRole('heading', { name: 'public.leaderboard_title' })).not.toBeInTheDocument();
    const section = screen.getByRole('heading', { level: 2, name: 'public.winners_title' }).closest('section') as HTMLElement;
    expect(within(screen.getByRole('complementary', { name: 'public.aside_label' })).getByRole('heading', { name: 'public.winners_title' }))
      .toBeInTheDocument();
    // Same order as the ranking would have: after the prizes, before the terms.
    expect(follows(prizesSection(), section)).toBe(true);
    expect(follows(section, screen.getByRole('heading', { name: 'public.terms' }))).toBe(true);

    const list = within(section).getByRole('list');
    expect(list.tagName).toBe('OL');
    let rows = within(list).getAllByRole('listitem');
    expect(rows).toHaveLength(3);
    expect(rows[0]).toHaveTextContent('Ganhador 1');
    expect(rows[0]).toHaveTextContent('Prêmio 1');

    await user.click(within(section).getByRole('button', { name: /public\.winners_show_all\(count=4\)/ }));
    rows = within(list).getAllByRole('listitem');
    expect(rows).toHaveLength(4);
    expect(rows[3]).toHaveTextContent('leaderboard.you_suffix');
    expect(rows[3]).toHaveClass('bg-accent-subtle');
  });

  it('ended without winners keeps the ranking', () => {
    renderView({ campaign: ended, campaignOpen: false, winners: [] });
    expect(screen.getByRole('heading', { name: 'public.leaderboard_title' })).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'public.winners_title' })).not.toBeInTheDocument();
  });

  it('an open campaign or the preview never shows winners', () => {
    const { unmount } = renderView({ winners: WINNERS });
    expect(screen.queryByRole('heading', { name: 'public.winners_title' })).not.toBeInTheDocument();
    unmount();
    renderView({ mode: 'preview', campaign: ended, campaignOpen: false, winners: WINNERS });
    expect(screen.queryByRole('heading', { name: 'public.winners_title' })).not.toBeInTheDocument();
  });

  it('isCampaignEnded: Ended/Archived or past the end; a paused or open campaign has not ended', () => {
    const now = Date.now();
    expect(isCampaignEnded(baseCampaign({ status: 3 }), now)).toBe(true);
    expect(isCampaignEnded(baseCampaign({ status: 5 }), now)).toBe(true);
    expect(isCampaignEnded(baseCampaign({ status: 2, endTime: utc(-DAY_MS) }), now)).toBe(true);
    expect(isCampaignEnded(baseCampaign({ status: 2 }), now)).toBe(false);
    expect(isCampaignEnded(baseCampaign({ status: 4, endTime: utc(-DAY_MS) }), now)).toBe(false);
    expect(isCampaignEnded(baseCampaign({ status: 2, endTime: null }), now)).toBe(false);
  });

  it('paused: "A participação está pausada no momento."', () => {
    renderView({ campaign: baseCampaign({ status: 4 }), campaignOpen: false });
    expect(screen.getByRole('heading', { name: 'public.paused_title' })).toBeInTheDocument();
    expect(screen.getByText('public.paused_text')).toBeInTheDocument();
    expect(screen.queryByTestId('sticky-bar')).not.toBeInTheDocument();
  });

  it('scheduled: "Começa em", the form as today and no bar', () => {
    renderView({ campaign: baseCampaign({ status: 1, startTime: utc(3 * DAY_MS) }), campaignOpen: false });
    expect(screen.getByRole('heading', { level: 2, name: 'public.starts_in' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'public.join_title' })).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'public.closed_title' })).not.toBeInTheDocument();
    expect(screen.queryByTestId('sticky-bar')).not.toBeInTheDocument();
  });
});

describe('US5: builder preview', () => {
  it('always the compact band, no bar, no observer, no iframe', async () => {
    const user = userEvent.setup();
    mockContainerWidth(1104);
    const observer = mockIntersectionObserver();
    const { container } = renderView({
      mode: 'preview',
      idPrefix: 'pv-',
      campaign: baseCampaign({ youtubeUrl: 'https://youtu.be/dQw4w9WgXcQ' }),
    });

    expect(container.querySelector('[data-page-band]')).toHaveAttribute('data-page-band', 'compact');
    expect(screen.queryByTestId('sticky-bar')).not.toBeInTheDocument();
    expect(observer.constructed).not.toHaveBeenCalled();
    // One column: the prize teaser shows, 3 prizes, 4 tasks.
    expect(screen.getByRole('link', { name: /public\.prize_teaser/ })).toHaveAttribute('href', '#pv-prizes');
    expect(within(prizesSection()).getAllByRole('listitem')).toHaveLength(3);
    expect(within(tasksSection()).getAllByRole('article')).toHaveLength(4);

    await user.click(screen.getByRole('button', { name: 'public.watch_video' }));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(document.querySelector('iframe')).toBeNull();
  });
});
