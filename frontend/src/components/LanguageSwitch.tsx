import { App, Button } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { setPreferences } from '../api/profile';
import { useSession } from '../api/session';
import { toLanguage } from '../providers/i18n';

export function LanguageSwitch() {
  const { t, i18n } = useTranslation();
  const { user } = useSession();
  const { message } = App.useApp();
  const [pending, setPending] = useState(false);
  const target = toLanguage(i18n.resolvedLanguage) === 'am' ? 'en' : 'am';

  async function switchLanguage() {
    setPending(true);
    try {
      if (user) {
        await setPreferences({ language: target });
      } else {
        await i18n.changeLanguage(target);
      }
    } catch (error) {
      void message.error(error instanceof Error ? error.message : t('errors.UNKNOWN'));
    } finally {
      setPending(false);
    }
  }

  return (
    <Button
      data-testid="lang-switch"
      aria-label={t('profile.languageSwitch', { language: t(target === 'am' ? 'profile.amharic' : 'profile.english') })}
      type="text"
      size="large"
      loading={pending}
      onClick={() => void switchLanguage()}
    >
      {t(target === 'am' ? 'common.switchToAmharic' : 'common.switchToEnglish')}
    </Button>
  );
}
