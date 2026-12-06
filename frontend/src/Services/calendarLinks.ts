/**
 * "Adicionar à agenda" (type 49, research R6): the event is built in the browser, without backend
 * or external service. `buildIcs` writes an RFC 5545 calendar file and `googleCalendarUrl` the
 * Google Calendar "TEMPLATE" link. The points are credited when the participant picks an option
 * (honor system).
 *
 * Dates: the API keeps UTC `timestamp without time zone` (no `Z`, read with `parseUtcDate`). The
 * builder edits the event dates as wall time in the campaign timezone (`datetime-local`), converted
 * with `wallTimeToUtcIso` / `utcIsoToWallTime`.
 */
import { parseUtcDate } from './apiHelpers';
import { resolveCampaignTimezone } from './entryMethodState';

/** Event without end, or the campaign end used as the event: 1 hour long. */
export const DEFAULT_EVENT_DURATION_MS = 60 * 60 * 1000;

export interface CalendarEvent {
  title: string;
  start: Date;
  end: Date;
  /** Free text (e.g. the task instruction); the campaign link is appended to it. */
  description?: string | null;
  /** Campaign public page */
  url?: string | null;
  /** Stable id of the event (`UID`); generated when absent. */
  uid?: string | null;
}

/** Entry fields used for the event (`EntryMethodData` satisfies it). */
export interface CalendarEntryInput {
  entryLabel?: string | null;
  eventStartAt?: string | null;
  eventEndAt?: string | null;
}

/** Campaign fields used as the default event. */
export interface CalendarCampaignInput {
  title: string;
  /** UTC `timestamp without time zone` */
  endTime: string | null;
}

const pad = (value: number, size = 2): string => String(value).padStart(size, '0');

/** `YYYYMMDDTHHMMSSZ` (UTC "form #2" of RFC 5545 §3.3.5). */
export const toIcsUtc = (date: Date): string =>
  `${pad(date.getUTCFullYear(), 4)}${pad(date.getUTCMonth() + 1)}${pad(date.getUTCDate())}`
  + `T${pad(date.getUTCHours())}${pad(date.getUTCMinutes())}${pad(date.getUTCSeconds())}Z`;

/** TEXT value escaping (RFC 5545 §3.3.11): `\`, `;`, `,` and line breaks. */
export const escapeIcsText = (value: string): string =>
  value
    .replace(/\\/g, '\\\\')
    .replace(/;/g, '\\;')
    .replace(/,/g, '\\,')
    .replace(/\r\n|\r|\n/g, '\\n');

/** Content line folding (RFC 5545 §3.1): at most 75 octets per line, continuation lines start with a space. */
export const foldIcsLine = (line: string): string => {
  const encoder = new TextEncoder();
  if (encoder.encode(line).length <= 75) return line;
  const parts: string[] = [];
  let current = '';
  let currentBytes = 0;
  // The first line holds 75 octets; the continuation lines 74 (plus the leading space).
  let limit = 75;
  for (const char of line) {
    const bytes = encoder.encode(char).length;
    if (currentBytes + bytes > limit) {
      parts.push(current);
      current = '';
      currentBytes = 0;
      limit = 74;
    }
    current += char;
    currentBytes += bytes;
  }
  parts.push(current);
  return parts.join('\r\n ');
};

const randomId = (): string => {
  const cryptoApi = typeof globalThis.crypto !== 'undefined' ? globalThis.crypto : undefined;
  if (cryptoApi && typeof cryptoApi.randomUUID === 'function') return cryptoApi.randomUUID();
  return `${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 10)}`;
};

/** Event description: the free text followed by the campaign link. */
const describe = (event: CalendarEvent): string =>
  [event.description?.trim(), event.url?.trim()].filter((part): part is string => !!part).join('\n\n');

/** Valid end: after the start, otherwise start + 1 hour. */
const safeEnd = (event: CalendarEvent): Date =>
  event.end.getTime() > event.start.getTime() ? event.end : new Date(event.start.getTime() + DEFAULT_EVENT_DURATION_MS);

/**
 * RFC 5545 calendar (`VCALENDAR` with one `VEVENT`): `UID`, `DTSTAMP`, `DTSTART`/`DTEND` in UTC,
 * `SUMMARY` and `DESCRIPTION` (with the campaign link). Lines end with CRLF and are folded.
 */
export const buildIcs = (event: CalendarEvent, now: Date = new Date()): string => {
  const description = describe(event);
  const lines = [
    'BEGIN:VCALENDAR',
    'VERSION:2.0',
    'PRODID:-//Viralt//Campaign Calendar//PT',
    'CALSCALE:GREGORIAN',
    'METHOD:PUBLISH',
    'BEGIN:VEVENT',
    `UID:${escapeIcsText(event.uid?.trim() || randomId())}@viralt`,
    `DTSTAMP:${toIcsUtc(now)}`,
    `DTSTART:${toIcsUtc(event.start)}`,
    `DTEND:${toIcsUtc(safeEnd(event))}`,
    `SUMMARY:${escapeIcsText(event.title)}`,
    ...(description ? [`DESCRIPTION:${escapeIcsText(description)}`] : []),
    ...(event.url?.trim() ? [`URL:${event.url.trim()}`] : []),
    'END:VEVENT',
    'END:VCALENDAR',
  ];
  return `${lines.map(foldIcsLine).join('\r\n')}\r\n`;
};

/** File name of the `.ics` (letters, digits and hyphens of the title). */
export const icsFileName = (title: string): string => {
  const base = title
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .slice(0, 60);
  return `${base || 'evento'}.ics`;
};

/** Downloads the event as an `.ics` file (Blob + temporary link). */
export const downloadIcs = (event: CalendarEvent, fileName: string = icsFileName(event.title)): void => {
  const blob = new Blob([buildIcs(event)], { type: 'text/calendar;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  link.rel = 'noopener';
  document.body.appendChild(link);
  link.click();
  document.body.removeChild(link);
  // Revoked after the click was handled (Safari reads the URL asynchronously).
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
};

/** Google Calendar "add event" link: `action=TEMPLATE&text&dates&details` (dates in UTC). */
export const googleCalendarUrl = (event: CalendarEvent): string => {
  const dates = `${toIcsUtc(event.start)}/${toIcsUtc(safeEnd(event))}`;
  const params = [
    'action=TEMPLATE',
    `text=${encodeURIComponent(event.title)}`,
    `dates=${dates}`,
  ];
  const details = describe(event);
  if (details) params.push(`details=${encodeURIComponent(details)}`);
  return `https://calendar.google.com/calendar/render?${params.join('&')}`;
};

/**
 * Event of an "Adicionar à agenda" task (components.md §27.7): title = `entryLabel` or the campaign
 * title; start/end = `eventStartAt`/`eventEndAt` of the task; without them, a 1-hour event ending at
 * the campaign end. `null` when there is no date at all (the API refuses to publish that task).
 */
export const resolveCalendarEvent = (
  entry: CalendarEntryInput,
  campaign: CalendarCampaignInput,
): { title: string; start: Date; end: Date; hasEnd: boolean } | null => {
  const title = entry.entryLabel?.trim() || campaign.title.trim();
  const start = parseUtcDate(entry.eventStartAt ?? null);
  const end = parseUtcDate(entry.eventEndAt ?? null);
  const hasStart = !Number.isNaN(start);
  const hasEnd = !Number.isNaN(end);

  if (hasStart && hasEnd) {
    return { title, start: new Date(start), end: new Date(end > start ? end : start + DEFAULT_EVENT_DURATION_MS), hasEnd: true };
  }
  if (hasStart) return { title, start: new Date(start), end: new Date(start + DEFAULT_EVENT_DURATION_MS), hasEnd: false };
  if (hasEnd) return { title, start: new Date(end - DEFAULT_EVENT_DURATION_MS), end: new Date(end), hasEnd: true };

  const campaignEnd = parseUtcDate(campaign.endTime);
  if (Number.isNaN(campaignEnd)) return null;
  return { title, start: new Date(campaignEnd - DEFAULT_EVENT_DURATION_MS), end: new Date(campaignEnd), hasEnd: true };
};

// ---------------------------------------------------------------------------------------------
// Wall time in the campaign timezone <-> UTC (builder `datetime-local` fields)
// ---------------------------------------------------------------------------------------------

const WALL_TIME = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})(?::(\d{2}))?/;

const zonedFormatterCache = new Map<string, Intl.DateTimeFormat>();

const zonedFormatter = (timeZone: string): Intl.DateTimeFormat => {
  const cached = zonedFormatterCache.get(timeZone);
  if (cached) return cached;
  const formatter = new Intl.DateTimeFormat('en-US', {
    timeZone,
    hourCycle: 'h23',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
  });
  zonedFormatterCache.set(timeZone, formatter);
  return formatter;
};

/** Wall-time parts of an instant in the timezone. */
const zonedParts = (instant: number, timeZone: string): { y: number; mo: number; d: number; h: number; mi: number; s: number } => {
  const parts = zonedFormatter(timeZone).formatToParts(new Date(instant));
  const part = (type: Intl.DateTimeFormatPartTypes): number => Number(parts.find((p) => p.type === type)?.value ?? '0');
  return { y: part('year'), mo: part('month'), d: part('day'), h: part('hour') % 24, mi: part('minute'), s: part('second') };
};

/** Offset (ms) of the timezone at an instant: wall time read as UTC minus the instant. */
const zoneOffset = (instant: number, timeZone: string): number => {
  const seconds = instant - (((instant % 1000) + 1000) % 1000);
  const p = zonedParts(seconds, timeZone);
  return Date.UTC(p.y, p.mo - 1, p.d, p.h, p.mi, p.s) - seconds;
};

/**
 * `datetime-local` value (wall time in the campaign timezone) → UTC ISO without `Z`
 * (`2026-12-20T22:00:00`), the format of the API. `null` for an empty or invalid value.
 */
export const wallTimeToUtcIso = (wall: string | null | undefined, timezone: string | null | undefined): string | null => {
  const match = WALL_TIME.exec((wall ?? '').trim());
  if (!match) return null;
  const [, y, mo, d, h, mi, s] = match;
  const guess = Date.UTC(Number(y), Number(mo) - 1, Number(d), Number(h), Number(mi), Number(s ?? '0'));
  if (Number.isNaN(guess)) return null;
  const timeZone = resolveCampaignTimezone(timezone);
  const first = guess - zoneOffset(guess, timeZone);
  const instant = guess - zoneOffset(first, timeZone);
  return new Date(instant).toISOString().slice(0, 19);
};

/** UTC value of the API → `datetime-local` value (`YYYY-MM-DDTHH:mm`) in the campaign timezone; '' when empty. */
export const utcIsoToWallTime = (iso: string | null | undefined, timezone: string | null | undefined): string => {
  const instant = parseUtcDate(iso ?? null);
  if (Number.isNaN(instant)) return '';
  const p = zonedParts(instant, resolveCampaignTimezone(timezone));
  return `${pad(p.y, 4)}-${pad(p.mo)}-${pad(p.d)}T${pad(p.h)}:${pad(p.mi)}`;
};

/** Date and time of an instant in the campaign timezone, in the active language. */
export const formatInstant = (
  instant: Date | number,
  timezone: string | null | undefined,
  locale: string,
  options: Intl.DateTimeFormatOptions = { dateStyle: 'medium', timeStyle: 'short' },
): string => {
  const date = typeof instant === 'number' ? new Date(instant) : instant;
  try {
    return new Intl.DateTimeFormat(locale, { ...options, timeZone: resolveCampaignTimezone(timezone) }).format(date);
  } catch {
    return date.toISOString();
  }
};
