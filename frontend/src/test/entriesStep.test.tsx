// T028 (US1): "Métodos de pontuar" step of the campaign builder.
import { useState } from 'react';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import EntriesStep from '../Pages/CampaignBuilderPage/steps/EntriesStep';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import { hasEntryMethodErrors, unreachableUnlockTotal } from '../Services/entryMethodValidation';
import type { EntryMethodFormItem } from '../types/campaignEntry';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const item = (overrides: Partial<EntryMethodFormItem> = {}): EntryMethodFormItem => ({
  key: 'a',
  entryType: ENTRY_ACTION_TYPE.VISIT_PAGE,
  title: 'Visite nosso site',
  entries: 1,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  targetUrl: 'https://example.com',
  ...overrides,
});

let latest: EntryMethodFormItem[] = [];

const Harness = ({ initial = [], showAllErrors = false }: { initial?: EntryMethodFormItem[]; showAllErrors?: boolean }) => {
  const [items, setItems] = useState<EntryMethodFormItem[]>(initial);
  latest = items;
  return (
    <MemoryRouter>
      <ConfirmProvider>
        <EntriesStep items={items} onChange={setItems} showAllErrors={showAllErrors} />
      </ConfirmProvider>
    </MemoryRouter>
  );
};

const titleInputs = (): HTMLInputElement[] =>
  screen.getAllByLabelText(/campaignBuilder\.entries\.fields\.title/) as HTMLInputElement[];

describe('EntriesStep', () => {
  beforeEach(() => {
    latest = [];
  });

  it('adds a VisitPage task through the picker; "coming soon" actions do nothing', async () => {
    const user = userEvent.setup();
    render(<Harness />);

    await user.click(screen.getByRole('button', { name: 'campaignBuilder.entries.add' }));
    const dialog = await screen.findByRole('dialog');

    // An unavailable action (level 4: "Compra na Shopify") stays focusable (aria-disabled) and does
    // not close the picker.
    const shopify = within(dialog).getByRole('button', { name: /entryActions\.shopifyPurchase\.name/ });
    expect(shopify).toHaveAttribute('aria-disabled', 'true');
    await user.click(shopify);
    expect(screen.getByRole('dialog')).toBeInTheDocument();
    expect(latest).toHaveLength(0);

    await user.click(within(dialog).getByRole('button', { name: 'entryActions.visitPage.name' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(latest).toHaveLength(1);
    expect(latest[0]).toMatchObject({
      entryType: ENTRY_ACTION_TYPE.VISIT_PAGE,
      title: 'entryActions.visitPage.defaultLabel',
      entries: 1,
      mandatory: false,
      unlockAfterPoints: 0,
    });
    // The new task comes in collapsed, focused on its heading; the summary flags the missing URL.
    expect(screen.queryAllByLabelText(/campaignBuilder\.entries\.fields\.title/)).toHaveLength(0);
    await waitFor(() => expect(document.getElementById(`entry-${latest[0].key}-name`)).toHaveFocus());
    expect(document.getElementById(`entry-${latest[0].key}-summary`))
      .toHaveTextContent('campaignBuilder.entries.summaryNoUrl');

    // "Editar" opens the full form.
    await user.click(screen.getByRole('button', { name: 'campaignBuilder.entries.editNamed' }));
    expect(titleInputs()[0]).toHaveValue('entryActions.visitPage.defaultLabel');
    await waitFor(() => expect(titleInputs()[0]).toHaveFocus());
  }, 15_000); // Renders the whole picker catalog: slow under a loaded parallel run.

  it('starts collapsed and shows the target URL in the summary', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item({ key: 'a', targetUrl: 'https://example.com/promo' }), item({ key: 'b' })]} />);

    expect(screen.queryAllByLabelText(/campaignBuilder\.entries\.fields\.title/)).toHaveLength(0);
    expect(document.getElementById('entry-a-summary')).toHaveTextContent('https://example.com/promo');
    expect(document.getElementById('entry-a-summary')).not.toHaveTextContent('Visite nosso site');

    // Accordion: opening one task closes the other.
    const edits = () => screen.getAllByRole('button', { name: /campaignBuilder\.entries\.(editNamed|collapseNamed)/ });
    await user.click(edits()[0]);
    expect(titleInputs()).toHaveLength(1);
    await user.click(edits()[1]);
    expect(titleInputs()).toHaveLength(1);
    expect(edits()[0]).toHaveAttribute('aria-expanded', 'false');
    expect(edits()[1]).toHaveAttribute('aria-expanded', 'true');
  });

  it('flags an invalid URL on blur and blocks publishing', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item({ targetUrl: '' })]} />);
    await user.click(screen.getByRole('button', { name: 'campaignBuilder.entries.editNamed' }));

    const url = screen.getByLabelText(/campaignBuilder\.entries\.fields\.targetUrl/);
    await user.type(url, 'ftp://example.com');
    await user.tab();

    expect(url).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByText('campaignBuilder.entries.errors.urlInvalid')).toBeInTheDocument();
    expect(url.getAttribute('aria-describedby')).toContain('-error');
    expect(hasEntryMethodErrors(latest)).toBe(true);

    await user.clear(url);
    await user.type(url, 'https://example.com');
    expect(hasEntryMethodErrors(latest)).toBe(false);
  });

  it('shows every error at once after "Próximo" (showAllErrors), with the step alert', () => {
    render(<Harness initial={[item({ title: '  ', targetUrl: 'example.com' })]} showAllErrors />);

    expect(screen.getByText('campaignBuilder.entries.stepAlert')).toBeInTheDocument();
    expect(screen.getByLabelText(/campaignBuilder\.entries\.fields\.title/)).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByLabelText(/campaignBuilder\.entries\.fields\.targetUrl/)).toHaveAttribute('aria-invalid', 'true');
  });

  it('mandatory disables "unlock after" and resets it to 0', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item({ unlockAfterPoints: 5 }), item({ key: 'b', entries: 10 })]} />);
    await user.click(screen.getAllByRole('button', { name: 'campaignBuilder.entries.editNamed' })[0]);

    const unlock = screen.getAllByLabelText(/campaignBuilder\.entries\.fields\.unlock/)[0];
    expect(unlock).toBeEnabled();
    expect(unlock).toHaveValue(5);

    await user.click(screen.getAllByRole('checkbox', { name: /campaignBuilder\.entries\.fields\.mandatory/ })[0]);

    expect(unlock).toBeDisabled();
    expect(unlock).toHaveValue(0);
    expect(latest[0]).toMatchObject({ mandatory: true, unlockAfterPoints: 0 });
  });

  it('moves tasks with Up/Down; the ends are aria-disabled', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item({ key: 'a', title: 'A' }), item({ key: 'b', title: 'B' })]} />);

    const ups = screen.getAllByRole('button', { name: 'campaignBuilder.entries.moveUp' });
    const downs = screen.getAllByRole('button', { name: 'campaignBuilder.entries.moveDown' });
    expect(ups[0]).toHaveAttribute('aria-disabled', 'true');
    expect(downs[1]).toHaveAttribute('aria-disabled', 'true');

    // Up on the first item is ignored. (Accordion: order is read from the committed items,
    // since only one task's form is open at a time.)
    await user.click(ups[0]);
    expect(latest.map((entry) => entry.key)).toEqual(['a', 'b']);

    await user.click(downs[0]);
    expect(latest.map((entry) => entry.key)).toEqual(['b', 'a']);
    // Focus follows the moved item.
    await waitFor(() => expect(document.getElementById('entry-a-down')).toHaveFocus());

    await user.click(screen.getAllByRole('button', { name: 'campaignBuilder.entries.moveUp' })[1]);
    expect(latest.map((entry) => entry.key)).toEqual(['a', 'b']);
  });

  it('asks for confirmation before removing a task (saved or not)', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item({ key: 'a', title: 'A' }), item({ key: 'b', title: 'B', entryId: 7 })]} />);

    // Cancelling keeps the task.
    await user.click(screen.getAllByRole('button', { name: 'campaignBuilder.entries.removeNamed' })[0]);
    const cancelDialog = await screen.findByRole('alertdialog');
    await user.click(within(cancelDialog).getByRole('button', { name: 'shared.cancel' }));
    expect(latest.map((entry) => entry.key)).toEqual(['a', 'b']);

    // Confirming removes it — even for an unsaved task.
    await user.click(screen.getAllByRole('button', { name: 'campaignBuilder.entries.removeNamed' })[0]);
    const confirmDialog = await screen.findByRole('alertdialog');
    await user.click(within(confirmDialog).getByRole('button', { name: 'campaignBuilder.entries.remove' }));
    await waitFor(() => expect(latest.map((entry) => entry.key)).toEqual(['b']));
  });

  it('warns (without blocking) when the unlock threshold can never be reached', async () => {
    const user = userEvent.setup();
    const locked = item({ key: 'a', unlockAfterPoints: 5 });
    const other = item({ key: 'b', entries: 2 });
    render(<Harness initial={[locked, other]} />);
    await user.click(screen.getAllByRole('button', { name: 'campaignBuilder.entries.editNamed' })[0]);

    expect(screen.getByText('campaignBuilder.entries.warnings.unreachable')).toBeInTheDocument();
    const unlock = screen.getAllByLabelText(/campaignBuilder\.entries\.fields\.unlock/)[0];
    expect(unlock.getAttribute('aria-describedby')).toContain('entry-a-unlock-warning');
    expect(unlock).not.toHaveAttribute('aria-invalid');
    expect(hasEntryMethodErrors([locked, other])).toBe(false);

    // A daily task among the others makes the threshold reachable over time.
    expect(unreachableUnlockTotal(locked, [locked, { ...other, daily: true }])).toBeNull();
    expect(unreachableUnlockTotal(locked, [locked, other])).toBe(2);
  });
});
