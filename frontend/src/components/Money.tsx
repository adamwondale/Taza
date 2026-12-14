import { useTranslation } from 'react-i18next';
import { toLanguage } from '../providers/i18n';

export function Money({ value }: { value?: number | null }) {
  const { i18n } = useTranslation();
  if (value === undefined || value === null) {
    return null;
  }
  const language = toLanguage(i18n.resolvedLanguage);
  return (
    <span>
      {new Intl.NumberFormat(language === 'am' ? 'am-ET' : 'en-ET', {
        style: 'currency',
        currency: 'ETB',
      }).format(value)}
    </span>
  );
}
