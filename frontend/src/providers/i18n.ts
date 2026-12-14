import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import type { Language } from '../lib/ethiopianCalendar';
import am from './locales/am.json';
import en from './locales/en.json';

export function toLanguage(value: string | null | undefined): Language {
  return value === 'am' ? 'am' : 'en';
}

function storedLanguage(): Language {
  try {
    return toLanguage(window.localStorage.getItem('taza_lang'));
  } catch {
    return 'en';
  }
}

i18n.on('languageChanged', (language) => {
  if (typeof document !== 'undefined') {
    document.documentElement.lang = toLanguage(language);
  }
  try {
    window.localStorage.setItem('taza_lang', toLanguage(language));
  } catch {
    // The active language remains available if browser storage is disabled.
  }
});

void i18n.use(initReactI18next).init({
  resources: { am: { translation: am }, en: { translation: en } },
  lng: storedLanguage(),
  supportedLngs: ['am', 'en'],
  fallbackLng: 'en',
  interpolation: { escapeValue: false },
});

export default i18n;
