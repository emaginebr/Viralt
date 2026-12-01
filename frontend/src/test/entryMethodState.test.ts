// T035: participant-side state of an entry action (data-model §6) and the daily reset at local midnight.
import {
  getEntryMethodState, hasPendingMandatory, resolveCampaignTimezone, toCampaignLocalDate,
  type EntryCompletionInput, type EntryMethodRuleInput, type EntryMethodStateInput,
} from '../Services/entryMethodState';

const SP = 'America/Sao_Paulo';

const entry = (overrides: Partial<EntryMethodRuleInput> = {}): EntryMethodRuleInput => ({
  entryMethodId: 1,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  ...overrides,
});

const input = (overrides: Partial<EntryMethodStateInput> = {}): EntryMethodStateInput => ({
  entry: entry(),
  completions: [],
  totalPoints: 0,
  hasPendingMandatory: false,
  campaignOpen: true,
  timezone: SP,
  now: new Date('2026-12-01T15:00:00Z'),
  ...overrides,
});

const done = (entryMethodId: number, completedAt: string | null): EntryCompletionInput => ({ entryMethodId, completedAt });

describe('getEntryMethodState', () => {
  it('available: no rule applies', () => {
    expect(getEntryMethodState(input())).toEqual({ state: 'available', pointsMissing: 0 });
  });

  it('closed: the campaign is out of its period (wins over every other rule)', () => {
    const result = getEntryMethodState(input({
      campaignOpen: false,
      hasPendingMandatory: true,
      entry: entry({ unlockAfterPoints: 10 }),
      completions: [done(1, '2026-12-01T12:00:00')],
    }));
    expect(result).toEqual({ state: 'closed', pointsMissing: 0 });
  });

  it('waitingMandatory: a non-mandatory action while a mandatory one is pending (before locked)', () => {
    const result = getEntryMethodState(input({ hasPendingMandatory: true, entry: entry({ unlockAfterPoints: 5 }) }));
    expect(result).toEqual({ state: 'waitingMandatory', pointsMissing: 0 });
  });

  it('a pending mandatory action itself stays available', () => {
    const result = getEntryMethodState(input({ hasPendingMandatory: true, entry: entry({ mandatory: true }) }));
    expect(result.state).toBe('available');
  });

  it('locked: total below unlockAfterPoints, with pointsMissing', () => {
    const result = getEntryMethodState(input({ entry: entry({ unlockAfterPoints: 5 }), totalPoints: 2 }));
    expect(result).toEqual({ state: 'locked', pointsMissing: 3 });
  });

  it('unlocks when the total reaches unlockAfterPoints exactly', () => {
    const result = getEntryMethodState(input({ entry: entry({ unlockAfterPoints: 5 }), totalPoints: 5 }));
    expect(result).toEqual({ state: 'available', pointsMissing: 0 });
  });

  it('done: a non-daily action with any completion (only its own completions count)', () => {
    expect(getEntryMethodState(input({ completions: [done(1, '2026-10-01T10:00:00')] })).state).toBe('done');
    expect(getEntryMethodState(input({ completions: [done(1, null)] })).state).toBe('done');
    expect(getEntryMethodState(input({ completions: [done(2, '2026-12-01T12:00:00')] })).state).toBe('available');
  });

  it('doneToday: a daily action completed on the same local day', () => {
    const result = getEntryMethodState(input({
      entry: entry({ daily: true }),
      completions: [done(1, '2026-12-01T13:00:00')],
    }));
    expect(result).toEqual({ state: 'doneToday', pointsMissing: 0 });
  });

  it('a daily action completed on a previous day is available again (several rows)', () => {
    const result = getEntryMethodState(input({
      entry: entry({ daily: true }),
      completions: [done(1, '2026-11-29T13:00:00'), done(1, '2026-11-30T13:00:00')],
    }));
    expect(result.state).toBe('available');
  });

  describe('daily reset at local midnight (America/Sao_Paulo, UTC-3)', () => {
    // 2026-12-01T02:30Z = 23:30 of 30/11 in São Paulo. completedAt comes without Z (UTC).
    const completions = [done(1, '2026-12-01T02:30:00')];
    const daily = entry({ daily: true });

    it('is still doneToday at 23:59 local of 30/11 (02:59Z of 01/12)', () => {
      const result = getEntryMethodState(input({ entry: daily, completions, now: new Date('2026-12-01T02:59:00Z') }));
      expect(result.state).toBe('doneToday');
    });

    it('is available again at 00:30 local of 01/12 (03:30Z)', () => {
      const result = getEntryMethodState(input({ entry: daily, completions, now: new Date('2026-12-01T03:30:00Z') }));
      expect(result.state).toBe('available');
    });

    it('treats completedAt without Z as UTC (not as browser local time)', () => {
      // Same day in UTC but different days in São Paulo: only the campaign timezone matters.
      const result = getEntryMethodState(input({
        entry: daily,
        completions: [done(1, '2026-12-01T01:00:00')], // 22:00 of 30/11 local
        now: new Date('2026-12-01T12:00:00Z'), // 09:00 of 01/12 local
      }));
      expect(result.state).toBe('available');
    });

    it('accepts completedAt with an explicit zone designator', () => {
      const result = getEntryMethodState(input({
        entry: daily,
        completions: [done(1, '2026-12-01T10:00:00-03:00')],
        now: new Date('2026-12-01T20:00:00Z'),
      }));
      expect(result.state).toBe('doneToday');
    });
  });

  it('uses the campaign timezone: the same instants are another day in Asia/Tokyo', () => {
    // 2026-12-01T14:30Z = 23:30 of 01/12 in Tokyo; 15:30Z = 00:30 of 02/12.
    const result = getEntryMethodState(input({
      entry: entry({ daily: true }),
      completions: [done(1, '2026-12-01T14:30:00')],
      timezone: 'Asia/Tokyo',
      now: new Date('2026-12-01T15:30:00Z'),
    }));
    expect(result.state).toBe('available');
  });

  it('empty or invalid timezone falls back to America/Sao_Paulo', () => {
    const base = {
      entry: entry({ daily: true }),
      completions: [done(1, '2026-12-01T02:30:00')],
      now: new Date('2026-12-01T02:59:00Z'),
    };
    // In UTC these would be the same day either way; at 03:30Z São Paulo already turned the day.
    for (const timezone of ['', null, undefined, 'Not/AZone']) {
      expect(getEntryMethodState(input({ ...base, timezone })).state).toBe('doneToday');
      expect(getEntryMethodState(input({ ...base, timezone, now: new Date('2026-12-01T03:30:00Z') })).state).toBe('available');
    }
    expect(resolveCampaignTimezone('Not/AZone')).toBe(SP);
    expect(resolveCampaignTimezone('')).toBe(SP);
  });
});

describe('toCampaignLocalDate', () => {
  it('returns the calendar date in the timezone (YYYY-MM-DD)', () => {
    expect(toCampaignLocalDate(new Date('2026-12-01T02:30:00Z'), SP)).toBe('2026-11-30');
    expect(toCampaignLocalDate(new Date('2026-12-01T03:30:00Z'), SP)).toBe('2026-12-01');
    expect(toCampaignLocalDate(Number.NaN, SP)).toBeNull();
  });
});

describe('hasPendingMandatory', () => {
  const entries = [
    entry({ entryMethodId: 1, mandatory: true }),
    entry({ entryMethodId: 2 }),
    entry({ entryMethodId: 3, mandatory: true }),
  ];

  it('is true while some mandatory action has no completion', () => {
    expect(hasPendingMandatory(entries, [])).toBe(true);
    expect(hasPendingMandatory(entries, [done(1, '2026-12-01T10:00:00'), done(2, '2026-12-01T10:00:00')])).toBe(true);
  });

  it('is false when every mandatory action is completed', () => {
    expect(hasPendingMandatory(entries, [done(1, '2026-12-01T10:00:00'), done(3, null)])).toBe(false);
  });

  it('is false without mandatory actions', () => {
    expect(hasPendingMandatory([entry({ entryMethodId: 2 })], [])).toBe(false);
  });
});
