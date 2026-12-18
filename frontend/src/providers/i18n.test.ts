// VT-00-01
import { describe, expect, it } from 'vitest';
import am from './locales/am.json';
import en from './locales/en.json';

function translationKeys(messages: Record<string, unknown>, prefix = ''): string[] {
  return Object.entries(messages).flatMap(([key, value]) => {
    const path = prefix ? `${prefix}.${key}` : key;
    if (typeof value === 'object' && value !== null && !Array.isArray(value)) {
      return translationKeys(value as Record<string, unknown>, path);
    }
    return [path];
  }).sort();
}

describe('i18n key parity', () => {
  it('en and am have identical key sets', () => {
    const keys = translationKeys(en);
    expect(keys).toContain('app.title');
    expect(translationKeys(am)).toEqual(keys);
  });

  it('includes the P01 namespaces and non-empty translations for both languages', () => {
    // VT-01-03
    const values = (messages: Record<string, unknown>): unknown[] =>
      Object.values(messages).flatMap((value) =>
        typeof value === 'object' && value !== null && !Array.isArray(value)
          ? values(value as Record<string, unknown>)
          : [value],
      );

    const keys = translationKeys(en);
    for (const namespace of ['app', 'auth', 'nav', 'users', 'profile', 'roles', 'common', 'clients', 'items', 'suppliers']) {
      expect(keys.some((key) => key.startsWith(`${namespace}.`))).toBe(true);
    }
    expect(keys).toEqual(expect.arrayContaining([
      'errors.AUTH_INVALID_CREDENTIALS',
      'errors.AUTH_UNAUTHENTICATED',
      'errors.AUTH_FORBIDDEN',
      'errors.AUTH_RATE_LIMITED',
      'errors.VALIDATION_FAILED',
      'errors.UNKNOWN',
    ]));
    expect([...values(en), ...values(am)].every((value) => typeof value === 'string' && value.trim().length > 0)).toBe(true);
  });
});
