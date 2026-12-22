import { useQuery } from '@tanstack/react-query';
import { Alert, Button, Card, Empty, List, Spin, Tag, Typography } from 'antd';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { listOrders } from '../../api/orders';
import { getProfile } from '../../api/profile';
import { useSession } from '../../api/session';
import { DualDate } from '../../components/DualDate';

export function DashboardPage() {
  const { t } = useTranslation();
  const { user } = useSession();
  const canAuthorize = user?.permissions.includes('orders.authorize-production') ?? false;
  const profile = useQuery({
    queryKey: ['profile', user?.id],
    queryFn: ({ signal }) => getProfile(signal),
  });
  const readyToAuthorize = useQuery({
    queryKey: ['orders', 'ready-to-authorize', user?.id],
    queryFn: () => listOrders(new URLSearchParams({ status: 'SampleApproved', pageSize: '10' })),
    enabled: canAuthorize,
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
      {canAuthorize && (
        <Card title={t('dashboard.readyToAuthorize')} data-testid="ready-to-authorize">
          {readyToAuthorize.isPending && <Spin aria-label={t('common.loading')} />}
          {readyToAuthorize.error && (
            <Alert type="error" message={readyToAuthorize.error.message} />
          )}
          {readyToAuthorize.data && readyToAuthorize.data.items.length === 0 && (
            <Empty description={t('dashboard.readyToAuthorizeEmpty')} />
          )}
          {readyToAuthorize.data && readyToAuthorize.data.items.length > 0 && (
            <List
              dataSource={readyToAuthorize.data.items}
              renderItem={(order) => (
                <List.Item
                  actions={[
                    <Link key="view" to={`/orders/${order.id}`}>
                      <Button size="large" style={{ minHeight: 44 }}>
                        {t('dashboard.viewOrder')}
                      </Button>
                    </Link>,
                  ]}
                >
                  <List.Item.Meta
                    title={
                      <Link to={`/orders/${order.id}`}>
                        {`${order.orderNo} — ${order.title}`}
                      </Link>
                    }
                    description={
                      <>
                        <Typography.Text type="secondary">{order.clientName}</Typography.Text>{' '}
                        <Tag>{t('orders.materialStatuses.' + order.materialStatus, { defaultValue: order.materialStatus })}</Tag>
                      </>
                    }
                  />
                </List.Item>
              )}
            />
          )}
        </Card>
      )}
    </section>
  );
}
