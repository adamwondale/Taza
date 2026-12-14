export type EthDate = { year: number; month: number; day: number };
export type Language = 'en' | 'am';

const epoch = 1723856;
const months = {
  en: ['Meskerem', 'Tikimt', 'Hidar', 'Tahsas', 'Tir', 'Yekatit', 'Megabit', 'Miazia', 'Ginbot', 'Sene', 'Hamle', 'Nehase', 'Pagume'],
  am: ['መስከረም', 'ጥቅምት', 'ኅዳር', 'ታኅሣሥ', 'ጥር', 'የካቲት', 'መጋቢት', 'ሚያዝያ', 'ግንቦት', 'ሰኔ', 'ሐምሌ', 'ነሐሴ', 'ጳጉሜ'],
};

function parseDate(value: string | Date): Date {
  const date = typeof value === 'string' ? new Date(value) : value;
  if (!Number.isFinite(date.getTime())
      || (typeof value === 'string' && date.toISOString().slice(0, 10) !== value)) {
    throw new RangeError('Invalid Gregorian date.');
  }
  return date;
}

export function isEthLeapYear(year: number): boolean {
  return year % 4 === 3;
}

export function fromGregorian(value: string | Date): EthDate {
  const date = parseDate(value);
  const month = date.getUTCMonth() + 1;
  const adjustment = Math.trunc((14 - month) / 12);
  const y = date.getUTCFullYear() + 4800 - adjustment;
  const m = month + 12 * adjustment - 3;
  const jdn = date.getUTCDate() + Math.trunc((153 * m + 2) / 5) + 365 * y
    + Math.trunc(y / 4) - Math.trunc(y / 100) + Math.trunc(y / 400) - 32045;

  const era = jdn - epoch;
  const remainder = era % 1461;
  const lastDay = Math.trunc(remainder / 1460);
  const dayOfCycle = remainder % 365 + 365 * lastDay;
  return {
    year: 4 * Math.trunc(era / 1461) + Math.trunc(remainder / 365) - lastDay,
    month: Math.trunc(dayOfCycle / 30) + 1,
    day: dayOfCycle % 30 + 1,
  };
}

export function toGregorian({ year, month, day }: EthDate): string {
  const maxDay = month === 13 ? (isEthLeapYear(year) ? 6 : 5) : 30;
  if (![year, month, day].every(Number.isInteger)
      || year < 1 || month < 1 || month > 13 || day < 1 || day > maxDay) {
    throw new RangeError('Invalid Ethiopian date.');
  }
  const jdn = epoch + 365 * year + Math.trunc(year / 4) + 30 * (month - 1) + day - 1;
  return new Date((jdn - 2440588) * 86400000).toISOString().slice(0, 10);
}

export function formatEthDate(date: EthDate, language: Language): string {
  return `${months[language][date.month - 1]} ${date.day}, ${date.year}`;
}

export function formatGregorianDate(value: string, language: Language): string {
  return new Intl.DateTimeFormat(language === 'am' ? 'am-ET' : 'en-GB', {
    calendar: 'gregory',
    timeZone: 'UTC',
    day: 'numeric',
    month: 'short',
    year: 'numeric',
  }).format(parseDate(value));
}
