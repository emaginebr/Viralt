// T032 (US2, feature 008): "Como pontuar" step — own fields of the answer actions (6, 7, 8, 22, 49),
// the masked secret code with "Mostrar/Ocultar" and the collapsed summary without the code.
import { useState } from 'react';
import { fireEvent, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import EntriesStep, { type EntryStepCampaign } from '../Pages/CampaignBuilderPage/steps/EntriesStep';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import type { EntryMethodFormItem } from '../types/campaignEntry';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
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
  entryValue: '',
  instructions: '',
  eventStartAt: '',
  eventEndAt: '',
  ...overrides,
});

let latest: EntryMethodFormItem[] = [];

const Harness = ({ initial, campaign, showAllErrors = false }: {
  initial: EntryMethodFormItem[];
  campaign?: EntryStepCampaign;
  showAllErrors?: boolean;
}) => {
  const [items, setItems] = useState<EntryMethodFormItem[]>(initial);
  latest = items;
  return (
    <MemoryRouter>
      <ConfirmProvider>
        <EntriesStep items={items} onChange={setItems} showAllErrors={showAllErrors} campaign={campaign} />
      </ConfirmProvider>
    </MemoryRouter>
  );
};

const openForm = async (user: ReturnType<typeof userEvent.setup>) => {
  await user.click(screen.getByRole('button', { name: 'campaignBuilder.entries.editNamed' }));
};

describe('EntriesStep — answer actions', () => {
  beforeEach(() => {
    latest = [];
  });

  it('secret code: masked field with Mostrar/Ocultar; the summary says "Código definido", never the code', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item(T.SECRET_CODE, { entryValue: 'VIRALT2026' })]} />);

    const summary = document.getElementById('entry-a-summary')!;
    expect(summary).toHaveTextContent('campaignBuilder.entries.summaryCodeSet');
    expect(summary).not.toHaveTextContent('VIRALT2026');

    await openForm(user);
    const code = screen.getByLabelText(/campaignBuilder\.entries\.fields\.code$|campaignBuilder\.entries\.fields\.code\s/);
    // Starts hidden, also when editing a saved task.
    expect(code).toHaveAttribute('type', 'password');
    expect(code).toHaveValue('VIRALT2026');
    expect(code).toHaveAttribute('autocomplete', 'off');

    const toggle = screen.getByRole('button', { name: /campaignBuilder\.entries\.fields\.codeShow/ });
    expect(toggle).toHaveAttribute('aria-controls', code.id);
    await user.click(toggle);
    expect(code).toHaveAttribute('type', 'text');
    expect(screen.getByRole('button', { name: /campaignBuilder\.entries\.fields\.codeHide/ })).toHaveFocus();

    // The hint for the participant is a second, optional field.
    expect(screen.getByLabelText(/campaignBuilder\.entries\.fields\.codeTip/)).toBeInTheDocument();
    // Never in the page text, only as the field value.
    expect(document.body.textContent).not.toContain('VIRALT2026');
  });

  it('secret code: required, and spaces at the ends are trimmed on blur', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item(T.SECRET_CODE)]} />);
    expect(document.getElementById('entry-a-summary')).toHaveTextContent('campaignBuilder.entries.summaryCodeMissing');
    await openForm(user);

    const code = document.getElementById('entry-a-code') as HTMLInputElement;
    await user.click(code);
    await user.tab();
    expect(screen.getByText('campaignBuilder.entries.errors.codeRequired')).toBeInTheDocument();
    expect(code).toHaveAttribute('aria-invalid', 'true');

    await user.type(code, ' VIRALT2026 ');
    await user.tab();
    expect(latest[0].entryValue).toBe('VIRALT2026');
    expect(screen.queryByText('campaignBuilder.entries.errors.codeRequired')).not.toBeInTheDocument();
  });

  it('question: required question field with counter; summary shows the question', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item(T.BONUS_FORM_FIELD)]} />);
    await openForm(user);

    const question = screen.getByLabelText(/campaignBuilder\.entries\.fields\.question$|campaignBuilder\.entries\.fields\.question\s/);
    expect(question.tagName).toBe('TEXTAREA');
    expect(question).toHaveAttribute('maxlength', '300');
    await user.click(question);
    await user.tab();
    expect(screen.getByText('campaignBuilder.entries.errors.questionRequired')).toBeInTheDocument();

    await user.type(question, 'Qual seu sabor favorito?');
    expect(latest[0].entryLabel).toBe('Qual seu sabor favorito?');
    expect(document.getElementById('entry-a-summary')).toHaveTextContent('campaignBuilder.entries.summaryQuestion');
  });

  it('custom: instruction (required) and an optional link', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item(T.CREATE_YOUR_OWN)]} />);
    await openForm(user);

    const instructions = screen.getByLabelText(/campaignBuilder\.entries\.fields\.instructions$|campaignBuilder\.entries\.fields\.instructions\s/);
    expect(instructions).toBeRequired();
    const link = screen.getByLabelText(/campaignBuilder\.entries\.fields\.optionalLink/);
    expect(link).not.toBeRequired();

    await user.type(instructions, 'Marque dois amigos');
    expect(latest[0].instructions).toBe('Marque dois amigos');
  });

  it('wallet: optional network; summary "Qualquer rede" without it', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item(T.CRYPTO_WALLET)]} />);

    expect(document.getElementById('entry-a-summary')).toHaveTextContent('campaignBuilder.entries.summaryAnyNetwork');
    await openForm(user);
    const network = screen.getByLabelText(/campaignBuilder\.entries\.fields\.network/);
    expect(network).toHaveAttribute('maxlength', '60');
    await user.type(network, 'Ethereum');
    expect(document.getElementById('entry-a-summary')).toHaveTextContent('campaignBuilder.entries.summaryNetwork');
  });

  it('calendar: title and dates; without dates nor campaign end it asks for a date', () => {
    const campaign: EntryStepCampaign = { title: 'Café especial', endTime: '', timezone: 'America/Sao_Paulo' };
    render(<Harness initial={[item(T.ADD_TO_CALENDAR)]} campaign={campaign} showAllErrors />);

    expect(document.getElementById('entry-a-summary')).toHaveTextContent('campaignBuilder.entries.summaryEventMissing');
    expect(screen.getByLabelText(/campaignBuilder\.entries\.fields\.eventTitle/)).toHaveAttribute('placeholder', 'Café especial');
    const start = screen.getByLabelText(/campaignBuilder\.entries\.fields\.eventStart$|campaignBuilder\.entries\.fields\.eventStart\s/);
    const end = screen.getByLabelText(/campaignBuilder\.entries\.fields\.eventEnd$|campaignBuilder\.entries\.fields\.eventEnd\s/);
    expect(start).toHaveAttribute('type', 'datetime-local');
    expect(end).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByText('campaignBuilder.entries.errors.eventDateRequired')).toBeInTheDocument();

    fireEvent.change(end, { target: { value: '2026-12-20T21:00' } });
    expect(latest[0].eventEndAt).toBe('2026-12-20T21:00');
    expect(screen.queryByText('campaignBuilder.entries.errors.eventDateRequired')).not.toBeInTheDocument();
    expect(document.getElementById('entry-a-summary')).toHaveTextContent('campaignBuilder.entries.summaryEvent');
  });

  it('calendar: the end before the start is an error on the end field', async () => {
    const user = userEvent.setup();
    const campaign: EntryStepCampaign = { title: 'Café', endTime: '2026-12-31T23:00', timezone: 'UTC' };
    render(<Harness
      initial={[item(T.ADD_TO_CALENDAR, { eventStartAt: '2026-12-20T21:00', eventEndAt: '2026-12-20T19:00' })]}
      campaign={campaign}
    />);
    await openForm(user);

    const end = document.getElementById('entry-a-event-end') as HTMLInputElement;
    await user.click(end);
    await user.tab();
    expect(screen.getByText('campaignBuilder.entries.errors.eventEndBeforeStart')).toBeInTheDocument();
    expect(end).toHaveAttribute('aria-invalid', 'true');
  });

  it('link actions (other than VisitPage) use the "Link" field with the platform placeholder', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[item(T.TIKTOK, { title: 'Siga-nos' })]} />);

    expect(document.getElementById('entry-a-summary')).toHaveTextContent('campaignBuilder.entries.summaryNoLink');
    await openForm(user);
    const link = screen.getByLabelText(/campaignBuilder\.entries\.fields\.link/);
    expect(link).toBeRequired();
    expect(link).toHaveAttribute('placeholder', 'entryActions.tiktok.urlPlaceholder');
  });
});
