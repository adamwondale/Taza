import { DisconnectOutlined, LinkOutlined } from '@ant-design/icons';
import { Alert, Button, Card, Form, Select, Space, Switch, Tag, Tooltip, Typography } from 'antd';
import { QRCodeSVG } from 'qrcode.react';
import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { CalendarPreference, Me, TelegramLinkResponse } from '../../api/contracts';
import {
  createTelegramLink,
  deleteTelegramLink,
  getProfile,
  setPreferences,
  updateNotificationSettings,
} from '../../api/profile';
import { useSession } from '../../api/session';
import { MobileActionBar } from '../../components/MobileActionBar';
import { useMediaQuery } from '../../components/useMediaQuery';
import type { Language } from '../../lib/ethiopianCalendar';
import { toLanguage } from '../../providers/i18n';

type ProfileFields = { language: Language; calendarPref: CalendarPreference };

const ALL_NOTIFICATION_TYPES = [
  'order_created',
  'designer_assigned',
  'design_changes_requested',
  'proof_uploaded',
  'client_decision_logged',
  'ticket_created',
  'ticket_assigned',
  'sample_ready',
  'sample_approved',
  'production_completed',
  'ready_for_delivery',
  'stock.low',
  'stock.out',
  'stock.recovered',
  'material_shortage',
  'damage_request_pending',
  'deadline_in_two_days',
  'deadline_passed',
  'client_decision_pending',
  'payment_received',
  'cheque_bounced',
  'credit_overdue',
] as const;

const DEFAULT_CRITICAL_TYPES = new Set<string>([
  'designer_assigned',
  'ticket_assigned',
  'ticket_created',
  'client_decision_logged',
  'design_changes_requested',
  'sample_approved',
  'production_completed',
  'stock.out',
]);

function isSafeTelegramLink(url: string): boolean {
  try {
    const parsed = new URL(url);
    return parsed.protocol === 'https:' && parsed.hostname === 't.me';
  } catch {
    return false;
  }
}

export function ProfilePage() {
  const { t } = useTranslation();
  const { user } = useSession();
  const desktop = useMediaQuery('(min-width: 768px)');
  const [pending, setPending] = useState(false);
  const [notice, setNotice] = useState<{ type: 'success' | 'error'; text: string } | null>(null);

  const [profileDetails, setProfileDetails] = useState<Me | null>(null);
  const [telegramLink, setTelegramLink] = useState<TelegramLinkResponse | null>(null);
  const [telegramPending, setTelegramPending] = useState(false);
  const [telegramNotice, setTelegramNotice] = useState<{ type: 'success' | 'error'; text: string } | null>(null);

  const [mutedTypes, setMutedTypes] = useState<string[]>([]);
  const [settingsPending, setSettingsPending] = useState(false);
  const [settingsNotice, setSettingsNotice] = useState<{ type: 'success' | 'error'; text: string } | null>(null);

  const loadProfile = useCallback(async (signal?: AbortSignal) => {
    try {
      const me = await getProfile(signal);
      setProfileDetails(me);
      setMutedTypes(me.notificationMutedTypes ?? []);
    } catch {
      // Keep existing session values if background refresh is aborted.
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void loadProfile(controller.signal);
    return () => controller.abort();
  }, [user?.id, loadProfile]);

  if (!user) {
    return null;
  }

  async function save(values: ProfileFields) {
    setPending(true);
    setNotice(null);
    try {
      const updated = await setPreferences(values);
      setProfileDetails(updated);
      setNotice({ type: 'success', text: 'profile.updated' });
    } catch (error) {
      setNotice({ type: 'error', text: error instanceof Error ? error.message : t('errors.UNKNOWN') });
    } finally {
      setPending(false);
    }
  }

  async function handleGenerateTelegramLink() {
    setTelegramPending(true);
    setTelegramNotice(null);
    try {
      const link = await createTelegramLink();
      setTelegramLink(link);
    } catch (error) {
      setTelegramNotice({ type: 'error', text: error instanceof Error ? error.message : t('errors.UNKNOWN') });
    } finally {
      setTelegramPending(false);
    }
  }

  async function handleUnlinkTelegram() {
    setTelegramPending(true);
    setTelegramNotice(null);
    try {
      const updated = await deleteTelegramLink();
      setProfileDetails(updated);
      setTelegramLink(null);
      setTelegramNotice({ type: 'success', text: 'profile.telegram.unlinked' });
    } catch (error) {
      setTelegramNotice({ type: 'error', text: error instanceof Error ? error.message : t('errors.UNKNOWN') });
    } finally {
      setTelegramPending(false);
    }
  }

  async function handleToggleMute(eventType: string, muted: boolean) {
    const previous = mutedTypes;
    const next = muted
      ? Array.from(new Set([...previous, eventType]))
      : previous.filter((item) => item !== eventType);

    setMutedTypes(next);
    setSettingsPending(true);
    setSettingsNotice(null);
    try {
      const updated = await updateNotificationSettings(next);
      setProfileDetails(updated);
      setMutedTypes(updated.notificationMutedTypes ?? next);
      setSettingsNotice({ type: 'success', text: 'profile.notificationSettings.saved' });
    } catch (error) {
      setMutedTypes(previous);
      setSettingsNotice({ type: 'error', text: error instanceof Error ? error.message : t('errors.UNKNOWN') });
    } finally {
      setSettingsPending(false);
    }
  }

  const initialValues: ProfileFields = {
    language: toLanguage(user.language),
    calendarPref: user.calendarPref === 'gregorian' ? 'gregorian' : 'ethiopian',
  };

  const criticalSet = new Set<string>(
    profileDetails?.criticalNotificationTypes && profileDetails.criticalNotificationTypes.length > 0
      ? profileDetails.criticalNotificationTypes
      : Array.from(DEFAULT_CRITICAL_TYPES),
  );

  const isTelegramLinked = Boolean(profileDetails?.telegramLinked);
  const safeDeepLink = telegramLink && isSafeTelegramLink(telegramLink.deepLink) ? telegramLink.deepLink : null;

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
        <Form<ProfileFields>
          key={initialValues.language + initialValues.calendarPref}
          layout="vertical"
          initialValues={initialValues}
          onFinish={(values) => void save(values)}
        >
          <Form.Item label={t('profile.language')} name="language">
            <Select<Language>
              data-testid="profile-language"
              size="large"
              virtual={false}
              options={[
                { value: 'en', label: t('profile.english') },
                { value: 'am', label: t('profile.amharic') },
              ]}
            />
          </Form.Item>
          <Form.Item label={t('profile.calendar')} name="calendarPref">
            <Select<CalendarPreference>
              data-testid="profile-calendar"
              size="large"
              virtual={false}
              options={[
                { value: 'ethiopian', label: t('profile.ethiopian') },
                { value: 'gregorian', label: t('profile.gregorian') },
              ]}
            />
          </Form.Item>
          {desktop ? saveButton : <MobileActionBar>{saveButton}</MobileActionBar>}
        </Form>
      </Card>

      <Card
        className="profile-card"
        title={(
          <Space size={8} wrap>
            <span>{t('profile.telegram.title')}</span>
            <Tag color={isTelegramLinked ? 'success' : 'default'}>
              {isTelegramLinked ? t('profile.telegram.linked') : t('profile.telegram.notLinked')}
            </Tag>
          </Space>
        )}
      >
        <Space direction="vertical" size={12} style={{ width: '100%' }}>
          <Typography.Text type="secondary">{t('profile.telegram.description')}</Typography.Text>
          {telegramNotice && (
            <Alert
              showIcon
              type={telegramNotice.type}
              message={telegramNotice.type === 'success' ? t(telegramNotice.text) : telegramNotice.text}
            />
          )}
          <Space wrap>
            <Button
              type="primary"
              size="large"
              icon={<LinkOutlined />}
              loading={telegramPending}
              onClick={() => void handleGenerateTelegramLink()}
            >
              {t('profile.telegram.generateLink')}
            </Button>
            {isTelegramLinked && (
              <Button
                danger
                size="large"
                icon={<DisconnectOutlined />}
                loading={telegramPending}
                onClick={() => void handleUnlinkTelegram()}
              >
                {t('profile.telegram.unlink')}
              </Button>
            )}
          </Space>
          {safeDeepLink && (
            <div data-testid="telegram-link" className="telegram-link-panel">
              <Typography.Link
                href={safeDeepLink}
                target="_blank"
                rel="noopener noreferrer"
                className="notification-item-text"
              >
                {safeDeepLink}
              </Typography.Link>
              <Typography.Text type="secondary">{t('profile.telegram.expiresHint')}</Typography.Text>
              {desktop && (
                <div data-testid="telegram-qr" className="telegram-qr-box" aria-label={t('profile.telegram.qrAlt')}>
                  <QRCodeSVG value={safeDeepLink} size={160} />
                </div>
              )}
            </div>
          )}
        </Space>
      </Card>

      <Card className="profile-card" title={t('profile.notificationSettings.title')}>
        <Space direction="vertical" size={12} style={{ width: '100%' }}>
          <Typography.Text type="secondary">{t('profile.notificationSettings.description')}</Typography.Text>
          {settingsNotice && (
            <Alert
              showIcon
              type={settingsNotice.type}
              message={settingsNotice.type === 'success' ? t(settingsNotice.text) : settingsNotice.text}
            />
          )}
          <div className="notification-settings-list">
            {ALL_NOTIFICATION_TYPES.map((eventType) => {
              const isCritical = criticalSet.has(eventType);
              const isMuted = !isCritical && mutedTypes.includes(eventType);
              const switchControl = (
                <Switch
                  data-testid={`mute-${eventType}`}
                  checked={isMuted}
                  disabled={isCritical || settingsPending}
                  checkedChildren={t('profile.notificationSettings.muted')}
                  unCheckedChildren={t('profile.notificationSettings.active')}
                  onChange={(checked) => void handleToggleMute(eventType, checked)}
                />
              );

              return (
                <div key={eventType} className="notification-setting-row">
                  <Space size={8} wrap>
                    <Typography.Text>{t(`profile.notificationSettings.types.${eventType}`)}</Typography.Text>
                    {isCritical && <Tag color="warning">{t('profile.notificationSettings.criticalTag')}</Tag>}
                  </Space>
                  {isCritical ? (
                    <Tooltip title={t('profile.notificationSettings.criticalTooltip')}>
                      <span className="mute-switch-tooltip-anchor">{switchControl}</span>
                    </Tooltip>
                  ) : switchControl}
                </div>
              );
            })}
          </div>
        </Space>
      </Card>
    </section>
  );
}
