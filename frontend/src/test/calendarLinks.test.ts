// T032 (US2, feature 008): "Adicionar à agenda" — RFC 5545 .ics, Google Calendar link, default
// event (campaign end) and the wall time <-> UTC conversion of the builder.
import {
  buildIcs, downloadIcs, escapeIcsText, googleCalendarUrl, icsFileName, resolveCalendarEvent, toIcsUtc,
  utcIsoToWallTime, wallTimeToUtcIso, type CalendarEvent,
} from '../Services/calendarLinks';

const event = (overrides: Partial<CalendarEvent> = {}): CalendarEvent => ({
  title: 'Live, lançamento; parte 1',
  start: new Date(Date.UTC(2026, 11, 20, 22, 0, 0)),
  end: new Date(Date.UTC(2026, 11, 21, 0, 0, 0)),
  description: 'Traga sua dúvida\nAo vivo',
  url: 'https://viralt.app/c/demo',
  uid: 'campaign-entry-5',
  ...overrides,
});

const NOW = new Date(Date.UTC(2026, 11, 6, 12, 0, 0));

/** Content lines of an .ics, with the folded lines joined back (RFC 5545 §3.1). */
const unfold = (ics: string): string[] => ics.replace(/\r\n /g, '').split('\r\n');

describe('buildIcs', () => {
  it('writes a VCALENDAR with one VEVENT: UID, DTSTAMP, DTSTART/DTEND in UTC, SUMMARY and DESCRIPTION', () => {
    const ics = buildIcs(event(), NOW);
    const lines = unfold(ics);

    expect(ics.endsWith('\r\n')).toBe(true);
    expect(lines[0]).toBe('BEGIN:VCALENDAR');
    expect(lines).toContain('VERSION:2.0');
    expect(lines).toContain('BEGIN:VEVENT');
    expect(lines).toContain('UID:campaign-entry-5@viralt');
    expect(lines).toContain('DTSTAMP:20261206T120000Z');
    expect(lines).toContain('DTSTART:20261220T220000Z');
    expect(lines).toContain('DTEND:20261221T000000Z');
    expect(lines).toContain('SUMMARY:Live\\, lançamento\\; parte 1');
    // The description carries the campaign link; line breaks are escaped.
    expect(lines).toContain('DESCRIPTION:Traga sua dúvida\\nAo vivo\\n\\nhttps://viralt.app/c/demo');
    expect(lines).toContain('URL:https://viralt.app/c/demo');
    expect(lines).toContain('END:VEVENT');
    expect(lines[lines.length - 2]).toBe('END:VCALENDAR');
  });

  it('folds long lines at 75 octets', () => {
    const ics = buildIcs(event({ description: 'ã'.repeat(200) }), NOW);
    const encoder = new TextEncoder();
    ics.split('\r\n').forEach((line) => expect(encoder.encode(line).length).toBeLessThanOrEqual(75));
    expect(unfold(ics).some((line) => line === `DESCRIPTION:${'ã'.repeat(200)}\\n\\nhttps://viralt.app/c/demo`)).toBe(true);
  });

  it('uses start + 1 hour when the end is not after the start', () => {
    const start = new Date(Date.UTC(2026, 11, 20, 22, 0, 0));
    const lines = unfold(buildIcs(event({ start, end: start }), NOW));
    expect(lines).toContain('DTEND:20261220T230000Z');
  });

  it('escapes backslash, semicolon, comma and line breaks', () => {
    expect(escapeIcsText('a\\b;c,d\r\ne\nf')).toBe('a\\\\b\\;c\\,d\\ne\\nf');
    expect(toIcsUtc(new Date(Date.UTC(2026, 0, 2, 3, 4, 5)))).toBe('20260102T030405Z');
  });
});

describe('googleCalendarUrl', () => {
  it('builds the action=TEMPLATE link with text, dates (UTC) and details', () => {
    const url = googleCalendarUrl(event());
    expect(url.startsWith('https://calendar.google.com/calendar/render?action=TEMPLATE&')).toBe(true);
    const params = new URL(url).searchParams;
    expect(params.get('action')).toBe('TEMPLATE');
    expect(params.get('text')).toBe('Live, lançamento; parte 1');
    expect(params.get('dates')).toBe('20261220T220000Z/20261221T000000Z');
    expect(params.get('details')).toBe('Traga sua dúvida\nAo vivo\n\nhttps://viralt.app/c/demo');
  });
});

describe('downloadIcs', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('downloads a text/calendar Blob named after the title', () => {
    const created: Blob[] = [];
    const createObjectURL = vi.fn((blob: Blob) => { created.push(blob); return 'blob:ics'; });
    Object.defineProperty(URL, 'createObjectURL', { value: createObjectURL, configurable: true, writable: true });
    Object.defineProperty(URL, 'revokeObjectURL', { value: vi.fn(), configurable: true, writable: true });
    let download = '';
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      download = this.download;
    });

    downloadIcs(event());

    expect(createObjectURL).toHaveBeenCalledTimes(1);
    expect(created[0].type).toBe('text/calendar;charset=utf-8');
    expect(click).toHaveBeenCalledTimes(1);
    expect(download).toBe('live-lancamento-parte-1.ics');
    expect(icsFileName('***')).toBe('evento.ics');
  });
});

describe('resolveCalendarEvent', () => {
  const campaign = { title: 'Café especial', endTime: '2026-12-31T23:00:00' };

  it('uses the task title and dates when given', () => {
    const result = resolveCalendarEvent(
      { entryLabel: 'Live', eventStartAt: '2026-12-20T22:00:00', eventEndAt: '2026-12-21T00:00:00' },
      campaign,
    );
    expect(result?.title).toBe('Live');
    expect(result?.start.toISOString()).toBe('2026-12-20T22:00:00.000Z');
    expect(result?.end.toISOString()).toBe('2026-12-21T00:00:00.000Z');
    expect(result?.hasEnd).toBe(true);
  });

  it('only the start: 1-hour event, shown without end', () => {
    const result = resolveCalendarEvent({ eventStartAt: '2026-12-20T22:00:00' }, campaign);
    expect(result?.end.toISOString()).toBe('2026-12-20T23:00:00.000Z');
    expect(result?.hasEnd).toBe(false);
  });

  it('without dates: the campaign title and a 1-hour event ending at the campaign end', () => {
    const result = resolveCalendarEvent({ entryLabel: '  ' }, campaign);
    expect(result?.title).toBe('Café especial');
    expect(result?.start.toISOString()).toBe('2026-12-31T22:00:00.000Z');
    expect(result?.end.toISOString()).toBe('2026-12-31T23:00:00.000Z');
  });

  it('null when neither the task nor the campaign has a date', () => {
    expect(resolveCalendarEvent({}, { title: 'X', endTime: null })).toBeNull();
  });
});

describe('wall time <-> UTC (builder datetime-local fields)', () => {
  it('converts the campaign wall time to UTC without Z, and back', () => {
    expect(wallTimeToUtcIso('2026-12-20T19:00', 'America/Sao_Paulo')).toBe('2026-12-20T22:00:00');
    expect(utcIsoToWallTime('2026-12-20T22:00:00', 'America/Sao_Paulo')).toBe('2026-12-20T19:00');
    expect(wallTimeToUtcIso('2026-07-01T10:30', 'Europe/Lisbon')).toBe('2026-07-01T09:30:00');
    expect(utcIsoToWallTime('2026-07-01T09:30:00', 'Europe/Lisbon')).toBe('2026-07-01T10:30');
    expect(wallTimeToUtcIso('2026-12-20T19:00', 'UTC')).toBe('2026-12-20T19:00:00');
  });

  it('falls back to America/Sao_Paulo for an empty timezone and ignores empty values', () => {
    expect(wallTimeToUtcIso('2026-12-20T19:00', '')).toBe('2026-12-20T22:00:00');
    expect(wallTimeToUtcIso('', 'UTC')).toBeNull();
    expect(wallTimeToUtcIso('not a date', 'UTC')).toBeNull();
    expect(utcIsoToWallTime(null, 'UTC')).toBe('');
  });
});
