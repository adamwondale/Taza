import { useQuery } from '@tanstack/react-query';
import { Alert, Card, Spin, Typography } from 'antd';
import { useTranslation } from 'react-i18next';
import { getProfile } from '../../api/profile';
import { useSession } from '../../api/session';
import { DualDate } from '../../components/DualDate';

export function DashboardPage() {
  const { t } = useTranslation();
  const { user } = useSession();
  const profile = useQuery({
    queryKey: ['profile', user?.id],
    queryFn: ({ signal }) => getProfile(signal),
  });

  return (
    <section className="page-stack">
      <div className="page-title">
        <Typography.Title level={1}>{t('dashboard.title')}</Typography.Title>
        {user && <Typography.Text type="secondary">{t('dashboard.welcome', { name: user.name })}</Typography.Text>}
      </div>
      <Card title={t('dashboard.today')} className="dashboard-date">
        {profile.isPending && <Spin aria-label={t('common.loading')} />}
        {profile.error && <Alert type="error" message={profile.error.message} />}
        {profile.data && (
          <div data-testid="dashboard-today">
            <DualDate value={profile.data.serverToday} />
          </div>
        )}
      </Card>
    </section>
  );
}
