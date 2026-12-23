import { useQuery } from '@tanstack/react-query';
import { Alert, Button, Card, Col, Empty, List, Row, Spin, Statistic, Tag, Typography } from 'antd';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { getDesignerDashboard, getFloorDashboard, getManagerDashboard } from '../../api/dashboards';
import { listOrders } from '../../api/orders';
import { getProfile } from '../../api/profile';
import { useSession } from '../../api/session';
import { DualDate } from '../../components/DualDate';
import { Money } from '../../components/Money';

function ManagerDashboard() {
  const { t } = useTranslation();
  const { user } = useSession();
  const canAuthorize = user?.permissions.includes('orders.authorize-production') ?? false;
  const canSeePrices = user?.permissions.includes('prices.view') ?? false;

  const dashboard = useQuery({
    queryKey: ['dashboard', 'manager', user?.id],
    queryFn: getManagerDashboard,
  });

  const readyToAuthorize = useQuery({
    queryKey: ['orders', 'ready-to-authorize', user?.id],
    queryFn: () => listOrders(new URLSearchParams({ status: 'SampleApproved', pageSize: '10' })),
    enabled: canAuthorize,
  });

  if (dashboard.isPending) {
    return <Spin aria-label={t('common.loading')} />;
  }

  if (dashboard.error) {
    return <Alert type="error" message={dashboard.error.message} />;
  }

  const data = dashboard.data;
  const pendingCount = data.countsByStatus.pendingReview ?? 0;

  return (
    <div className="page-stack">
      <Row gutter={[16, 16]}>
        <Col xs={24} sm={12} lg={8}>
          <Card data-testid="dash-widget-pending">
            <Statistic title={t('dashboard.pending')} value={pendingCount} />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={8}>
          <Card data-testid="dash-widget-overdue">
            <Statistic title={t('dashboard.overdue')} value={data.overdueCount} />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={8}>
          <Card data-testid="dash-widget-awaiting-decision">
            <Statistic title={t('dashboard.awaitingClientDecision')} value={data.awaitingClientDecisionCount} />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={8}>
          <Card data-testid="dash-widget-ready-to-authorize">
            <Statistic title={t('dashboard.readyToAuthorize')} value={data.readyToAuthorizeCount} />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={8}>
          <Card data-testid="dash-widget-ready-for-delivery">
            <Statistic title={t('dashboard.readyForDelivery')} value={data.readyForDeliveryCount} />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={8}>
          <Card data-testid="dash-widget-stock-alerts">
            <Statistic title={t('dashboard.stockAlerts')} value={data.stockAlertsCount} />
          </Card>
        </Col>
        {canSeePrices && data.receivablesTotal !== undefined && (
          <Col xs={24} sm={12} lg={8}>
            <Card data-testid="dash-widget-receivables">
              <Statistic
                title={t('dashboard.receivables')}
                value={data.receivablesTotal}
                formatter={() => <Money value={data.receivablesTotal} />}
              />
            </Card>
          </Col>
        )}
      </Row>

      <Card title={t('dashboard.ordersByStatus')} data-testid="dash-widget-status-breakdown">
        <Row gutter={[8, 8]}>
          {Object.entries(data.countsByStatus).map(([status, count]) => (
            <Col key={status}>
              <Tag>{`${t('orders.statuses.' + status, { defaultValue: status })}: ${count}`}</Tag>
            </Col>
          ))}
        </Row>
      </Card>

      {canAuthorize && (
        <Card title={t('dashboard.readyToAuthorize')} data-testid="ready-to-authorize">
          {readyToAuthorize.isPending && <Spin aria-label={t('common.loading')} />}
          {readyToAuthorize.error && <Alert type="error" message={readyToAuthorize.error.message} />}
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
    </div>
  );
}

function FloorDashboard() {
  const { t, i18n } = useTranslation();
  const { user } = useSession();
  const dashboard = useQuery({
    queryKey: ['dashboard', 'floor', user?.id],
    queryFn: getFloorDashboard,
  });

  if (dashboard.isPending) {
    return <Spin aria-label={t('common.loading')} />;
  }

  if (dashboard.error) {
    return <Alert type="error" message={dashboard.error.message} />;
  }

  const data = dashboard.data;
  const isAm = (i18n.resolvedLanguage ?? 'en').startsWith('am');

  return (
    <div className="page-stack">
      <Row gutter={[16, 16]}>
        <Col xs={24} sm={12} lg={8}>
          <Card data-testid="dash-widget-open-tickets">
            <Statistic title={t('dashboard.floorOpenTickets')} value={data.openTicketsCount} />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={8}>
          <Card data-testid="dash-widget-paused">
            <Statistic title={t('dashboard.floorPausedTickets')} value={data.pausedTicketsCount} />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={8}>
          <Card data-testid="dash-widget-stock-alerts">
            <Statistic title={t('dashboard.floorStoreAlerts')} value={data.storeAlerts.length} />
          </Card>
        </Col>
      </Row>

      <Card title={t('dashboard.floorTicketsTitle', { floor: data.floor })} data-testid="dash-widget-floor-tickets">
        {data.tickets.length === 0 ? (
          <Empty description={t('dashboard.floorNoTickets')} />
        ) : (
          <List
            dataSource={data.tickets}
            renderItem={(ticket) => (
              <List.Item>
                <List.Item.Meta
                  title={
                    <Link to={`/floor`}>
                      {`${ticket.orderNo} — ${ticket.orderTitle}`}
                    </Link>
                  }
                  description={
                    <>
                      <Tag>{t('floor.types.' + ticket.type.toLowerCase(), { defaultValue: ticket.type })}</Tag>
                      <Tag>{t('floor.status.' + ticket.status.charAt(0).toLowerCase() + ticket.status.slice(1), { defaultValue: ticket.status })}</Tag>
                      {ticket.pauseReason && <Tag color="warning">{ticket.pauseReason}</Tag>}
                      <div><DualDate value={ticket.deadline} showBoth={false} /></div>
                    </>
                  }
                />
              </List.Item>
            )}
          />
        )}
      </Card>

      <Card title={t('dashboard.floorStoreAlerts')} data-testid="dash-widget-store-alerts">
        {data.storeAlerts.length === 0 ? (
          <Empty description={t('dashboard.floorNoAlerts')} />
        ) : (
          <List
            dataSource={data.storeAlerts}
            renderItem={(alert) => (
              <List.Item>
                <List.Item.Meta
                  title={`${alert.itemCode} — ${isAm ? alert.itemNameAm : alert.itemNameEn}`}
                  description={
                    <>
                      <Tag>{alert.locationCode}</Tag>
                      <Tag color={alert.state === 'out' ? 'error' : 'warning'}>{alert.state}</Tag>
                    </>
                  }
                />
              </List.Item>
            )}
          />
        )}
      </Card>
    </div>
  );
}

function DesignerDashboard() {
  const { t } = useTranslation();
  const { user } = useSession();
  const dashboard = useQuery({
    queryKey: ['dashboard', 'designer', user?.id],
    queryFn: getDesignerDashboard,
  });

  if (dashboard.isPending) {
    return <Spin aria-label={t('common.loading')} />;
  }

  if (dashboard.error) {
    return <Alert type="error" message={dashboard.error.message} />;
  }

  const data = dashboard.data;

  return (
    <div className="page-stack">
      <Row gutter={[16, 16]}>
        <Col xs={24} sm={12} lg={8}>
          <Card data-testid="dash-widget-queue">
            <Statistic title={t('dashboard.designerQueueCount')} value={data.myQueueCount} />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={8}>
          <Card data-testid="dash-widget-revisions">
            <Statistic title={t('dashboard.designerRevisionsCount')} value={data.revisionRequestsCount} />
          </Card>
        </Col>
      </Row>

      <Card title={t('dashboard.designerQueueTitle')} data-testid="dash-widget-designer-queue">
        {data.queue.length === 0 ? (
          <Empty description={t('dashboard.designerNoQueue')} />
        ) : (
          <List
            dataSource={data.queue}
            renderItem={(item) => (
              <List.Item
                actions={[
                  <Link key="open" to={`/orders/${item.orderId}`}>
                    <Button size="large" style={{ minHeight: 44 }}>{t('dashboard.viewOrder')}</Button>
                  </Link>,
                ]}
              >
                <List.Item.Meta
                  title={<Link to={`/orders/${item.orderId}`}>{`${item.orderNo} — ${item.title}`}</Link>}
                  description={
                    <>
                      <Typography.Text type="secondary">{item.clientName}</Typography.Text>{' '}
                      <Tag>{t('orders.priorities.' + item.priority.toLowerCase(), { defaultValue: item.priority })}</Tag>
                      <div><DualDate value={item.deadline} showBoth={false} /></div>
                    </>
                  }
                />
              </List.Item>
            )}
          />
        )}
      </Card>

      <Card title={t('dashboard.designerRevisionsTitle')} data-testid="dash-widget-revision-list">
        {data.revisionRequests.length === 0 ? (
          <Empty description={t('dashboard.designerNoRevisions')} />
        ) : (
          <List
            dataSource={data.revisionRequests}
            renderItem={(item) => (
              <List.Item
                actions={[
                  <Link key="open" to={`/orders/${item.orderId}`}>
                    <Button size="large" style={{ minHeight: 44 }}>{t('dashboard.viewOrder')}</Button>
                  </Link>,
                ]}
              >
                <List.Item.Meta
                  title={<Link to={`/orders/${item.orderId}`}>{`${item.orderNo} — ${item.title}`}</Link>}
                  description={
                    <>
                      <Tag color="warning">{t('dashboard.revisionsBadge', { count: item.designRevisions })}</Tag>
                      {item.latestRevisionNotes && (
                        <Typography.Paragraph style={{ marginBottom: 0, marginTop: 4 }}>
                          {item.latestRevisionNotes}
                        </Typography.Paragraph>
                      )}
                    </>
                  }
                />
              </List.Item>
            )}
          />
        )}
      </Card>
    </div>
  );
}

export function DashboardPage() {
  const { t } = useTranslation();
  const { user } = useSession();
  const profile = useQuery({
    queryKey: ['profile', user?.id],
    queryFn: ({ signal }) => getProfile(signal),
  });

  const permissions = user?.permissions ?? [];
  const isManagerView = permissions.includes('reports.operational') || permissions.includes('reports.finance');
  const isDesignerView = !isManagerView && permissions.includes('orders.upload-proof');
  const isFloorView = !isManagerView && !isDesignerView && permissions.includes('tickets.view-own');

  return (
    <section className="page-stack">
      <div className="page-title">
        <Typography.Title level={1}>{t('dashboard.title')}</Typography.Title>
        {user && <Typography.Text type="secondary">{t('dashboard.welcome', { name: user.name })}</Typography.Text>}
      </div>
      <Card title={t('dashboard.today')} className="dashboard-date" data-testid="dash-widget-today">
        {profile.isPending && <Spin aria-label={t('common.loading')} />}
        {profile.error && <Alert type="error" message={profile.error.message} />}
        {profile.data && (
          <div data-testid="dashboard-today">
            <DualDate value={profile.data.serverToday} />
          </div>
        )}
      </Card>
      {isManagerView && <ManagerDashboard />}
      {isFloorView && <FloorDashboard />}
      {isDesignerView && <DesignerDashboard />}
    </section>
  );
}
