import { Alert, Button, Card, Form, Select, Typography } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { CalendarPreference } from '../../api/contracts';
import { setPreferences } from '../../api/profile';
import { useSession } from '../../api/session';
import { MobileActionBar } from '../../components/MobileActionBar';
import { useMediaQuery } from '../../components/useMediaQuery';
import type { Language } from '../../lib/ethiopianCalendar';
import { toLanguage } from '../../providers/i18n';

type ProfileFields = { language: Language; calendarPref: CalendarPreference };

export function ProfilePage() {
  const { t } = useTranslation();
  const { user } = useSession();
  const desktop = useMediaQuery('(min-width: 768px)');
  const [pending, setPending] = useState(false);
  const [notice, setNotice] = useState<{ type: 'success' | 'error'; text: string } | null>(null);

  if (!user) {
    return null;
  }

  async function save(values: ProfileFields) {
    setPending(true);
    setNotice(null);
    try {
      await setPreferences(values);
      setNotice({ type: 'success', text: 'profile.updated' });
    } catch (error) {
      setNotice({ type: 'error', text: error instanceof Error ? error.message : t('errors.UNKNOWN') });
    } finally {
      setPending(false);
    }
  }

  const initialValues: ProfileFields = {
    language: toLanguage(user.language),
    calendarPref: user.calendarPref === 'gregorian' ? 'gregorian' : 'ethiopian',
  };

  const saveButton = (
    <Button type="primary" htmlType="submit" size="large" loading={pending} block={!desktop} data-testid="profile-save">
      {t('common.save')}
    </Button>
  );

  return (
    <section className="page-stack">
      <div className="page-title">
        <Typography.Title level={1}>{t('profile.title')}</Typography.Title>
        <Typography.Text type="secondary">{user.name}</Typography.Text>
      </div>
      <Card className="profile-card">
        {notice && (
          <Alert
            showIcon
            className="form-notice"
            type={notice.type}
            message={notice.type === 'success' ? t(notice.text) : notice.text}
          />
        )}
        <Form<ProfileFields> key={initialValues.language + initialValues.calendarPref} layout="vertical" initialValues={initialValues} onFinish={(values) => void save(values)}>
          <Form.Item label={t('profile.language')} name="language">
            <Select<Language> data-testid="profile-language" size="large" virtual={false} options={[
              { value: 'en', label: t('profile.english') },
              { value: 'am', label: t('profile.amharic') },
            ]} />
          </Form.Item>
          <Form.Item label={t('profile.calendar')} name="calendarPref">
            <Select<CalendarPreference> data-testid="profile-calendar" size="large" virtual={false} options={[
              { value: 'ethiopian', label: t('profile.ethiopian') },
              { value: 'gregorian', label: t('profile.gregorian') },
            ]} />
          </Form.Item>
          {desktop ? saveButton : <MobileActionBar>{saveButton}</MobileActionBar>}
        </Form>
      </Card>
    </section>
  );
}
