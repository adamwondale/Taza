import { describe, expect, it } from 'vitest';
import { formatEthDate, formatGregorianDate, fromGregorian, toGregorian } from './ethiopianCalendar';

describe('Ethiopian calendar', () => {
  it('matches the backend and round-trips Gregorian dates', () => {
    // VT-01-01
    expect(fromGregorian('2025-09-11')).toEqual({ year: 2018, month: 1, day: 1 });
    expect(fromGregorian('2023-09-12')).toEqual({ year: 2016, month: 1, day: 1 });
    expect(fromGregorian('2023-09-11')).toEqual({ year: 2015, month: 13, day: 6 });
    expect(fromGregorian('2025-09-10')).toEqual({ year: 2017, month: 13, day: 5 });
    expect(fromGregorian('2026-11-28')).toEqual({ year: 2019, month: 3, day: 19 });
    expect(() => toGregorian({ year: 2017, month: 13, day: 6 })).toThrow(RangeError);

    for (const day = new Date('2020-01-01'); day.getUTCFullYear() <= 2030; day.setUTCDate(day.getUTCDate() + 1)) {
      expect(toGregorian(fromGregorian(day))).toBe(day.toISOString().slice(0, 10));
    }
  });

  it('uses the Amharic month names and formats Gregorian dates separately', () => {
    // VT-01-02
    const date = { year: 2019, month: 3, day: 19 };
    expect(formatEthDate(date, 'am')).toBe('ኅዳር 19, 2019');
    expect(formatEthDate(date, 'en')).toBe('Hidar 19, 2019');
    expect(formatGregorianDate('2026-11-28', 'en')).toBe('28 Nov 2026');
  });
});
