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
});
