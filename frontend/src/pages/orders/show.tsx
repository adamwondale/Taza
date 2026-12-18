import { ArrowLeftOutlined, CopyOutlined, EditOutlined } from '@ant-design/icons';
import { useInvalidate, useOne } from '@refinedev/core';
import {
  Alert,
  App as AntApp,
  Button,
  Card,
  Descriptions,
  Space,
  Spin,
  Steps,
  Table,
  Tag,
  Timeline,
  Typography,
} from 'antd';
import type { TableProps } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useParams } from 'react-router';
import type { OrderDetail, OrderLine, OrderStatus } from '../../api/contracts';
import { duplicateOrder } from '../../api/orders';
import { useSession } from '../../api/session';
import { AllowedActions } from '../../components/AllowedActions';
import { DualDate } from '../../components/DualDate';
import { Money } from '../../components/Money';
import { StatusBadge } from '../../components/StatusBadge';
import { useMediaQuery } from '../../components/useMediaQuery';

function getOrderStep(status: OrderStatus): { current: number; stepStatus: 'process' | 'finish' | 'error' | 'wait' } {
  switch (status) {
    case 'pendingReview':
      return { current: 0, stepStatus: 'process' };
    case 'designInProgress':
    case 'proofUploaded':
    case 'awaitingDesignApproval':
    case 'designApproved':
      return { current: 1, stepStatus: 'process' };
    case 'sampleInProduction':
    case 'sampleReady':
    case 'awaitingSampleApproval':
    case 'sampleApproved':
      return { current: 2, stepStatus: 'process' };
    case 'massProductionActive':
    case 'productionCompleted':
      return { current: 3, stepStatus: 'process' };
    case 'readyForDelivery':
      return { current: 5, stepStatus: 'process' };
    case 'deliveredAndClosed':
      return { current: 5, stepStatus: 'finish' };
    case 'onHold':
      return { current: 0, stepStatus: 'wait' };
    case 'cancelled':
      return { current: 0, stepStatus: 'error' };
  }
}

export function OrderShowPage() {
  const { id } = useParams();
  const { t } = useTranslation();
  const { message } = AntApp.useApp();
  const navigate = useNavigate();
  const invalidate = useInvalidate();
  const { user } = useSession();
  const desktop = useMediaQuery('(min-width: 768px)');
  const canCreate = user?.permissions.includes('orders.create') ?? false;
  const [duplicating, setDuplicating] = useState(false);

  const { query, result: order } = useOne<OrderDetail>({
    resource: 'orders',
    id: id ?? '',
    queryOptions: { enabled: !!id, retry: false, gcTime: 0 },
  });

  if (query.isLoading) {
    return <Spin aria-label={t('common.loading')} />;
  }

  if (query.error || !order) {
    return <Alert showIcon type="error" message={query.error?.message ?? t('errors.NOT_FOUND')} />;
  }

  const showPrices = order.totalAmount !== undefined;
  const { current, stepStatus } = getOrderStep(order.status);

  async function handleDuplicate() {
    if (!order) {
      return;
    }
    setDuplicating(true);
    try {
      const created = await duplicateOrder(order.id);
      void message.success(t('orders.duplicated'));
      await invalidate({ resource: 'orders', invalidates: ['list'] });
      void navigate('/orders/' + created.id);
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setDuplicating(false);
    }
  }

  const lineColumns: NonNullable<TableProps<OrderLine>['columns']> = [
    { title: '#', dataIndex: 'lineNo', key: 'lineNo', width: 56 },
    {
      title: t('orders.lines.kind'),
      key: 'kind',
      render: (_, line) => <Tag>{t('orders.lineKinds.' + line.kind)}</Tag>,
    },
    {
      title: t('orders.lines.description'),
      key: 'description',
      render: (_, line) => (
        <Space direction="vertical" size={4}>
          <Typography.Text strong>{line.description}</Typography.Text>
          {line.sizeBreakdown && Object.keys(line.sizeBreakdown).length > 0 && (
            <Space wrap size={4}>
              {Object.entries(line.sizeBreakdown).map(([size, qty]) => (
                <Tag key={size}>{`${size}: ${qty}`}</Tag>
              ))}
            </Space>
          )}
        </Space>
      ),
    },
    {
      title: t('orders.lines.quantity'),
      key: 'quantity',
      render: (_, line) => `${line.quantity} ${line.unit}`,
    },
    ...(showPrices
      ? [
          {
            title: t('orders.lines.unitPrice'),
            key: 'unitPrice',
            render: (_: unknown, line: OrderLine) => <Money value={line.unitPrice} />,
          },
          {
            title: t('orders.lines.lineTotal'),
            key: 'lineTotal',
            render: (_: unknown, line: OrderLine) => <Money value={line.lineTotal} />,
          },
        ]
      : []),
  ];

  return (
    <section className="page-stack">
      <div className="page-title users-page-heading">
        <div>
          <Link to="/orders">
            <Button type="link" icon={<ArrowLeftOutlined />} style={{ paddingInlineStart: 0 }}>
              {t('orders.backToList')}
            </Button>
          </Link>
          <Space align="center" wrap>
            <Typography.Title level={1}>
              {`${order.orderNo} — ${order.title}`}
            </Typography.Title>
            <StatusBadge status={order.status} testId="order-status-badge" />
            <Tag data-testid="order-category">{t('orders.categories.' + order.category)}</Tag>
            {order.isOverdue && (
              <Tag color="error" data-testid="order-overdue-tag">
                {t('orders.overdue')}
              </Tag>
            )}
          </Space>
        </div>
        <Space wrap>
          {canCreate && order.status === 'pendingReview' && (
            <Link to={`/orders/${order.id}/edit`}>
              <Button data-testid="order-edit" size="large" icon={<EditOutlined />}>
                {t('orders.edit')}
              </Button>
            </Link>
          )}
          {canCreate && (
            <Button
              data-testid="order-duplicate"
              size="large"
              icon={<CopyOutlined />}
              loading={duplicating}
              onClick={() => void handleDuplicate()}
            >
              {t('orders.duplicate')}
            </Button>
          )}
        </Space>
      </div>

      <Card>
        <Steps
          size="small"
          direction={desktop ? 'horizontal' : 'vertical'}
          current={current}
          status={stepStatus}
          items={[
            { title: t('orders.steps.intake') },
            { title: t('orders.steps.design') },
            { title: t('orders.steps.sample') },
            { title: t('orders.steps.production') },
            { title: t('orders.steps.payment') },
            { title: t('orders.steps.delivery') },
          ]}
        />
      </Card>

      {(order.allowedActions.length > 0 || order.blockedActions.length > 0) && (
        <Card title={t('orders.actions.title')}>
          <AllowedActions order={order} onCompleted={() => { void query.refetch(); }} />
        </Card>
      )}

      <Card title={t('orders.details')}>
        <Descriptions column={{ xs: 1, md: 2 }}>
          <Descriptions.Item label={t('orders.fields.client')}>
            <Link to={`/clients/${order.clientId}`}>{order.clientName}</Link>
          </Descriptions.Item>
          <Descriptions.Item label={t('orders.fields.deadline')}>
            <DualDate value={order.deadline} />
          </Descriptions.Item>
          <Descriptions.Item label={t('orders.fields.priority')}>
            {t('orders.priorities.' + order.priority)}
          </Descriptions.Item>
          <Descriptions.Item label={t('orders.fields.sampleRequired')}>
            {t(order.sampleRequired ? 'orders.fields.yes' : 'orders.fields.no')}
          </Descriptions.Item>
          <Descriptions.Item label={t('orders.fields.materialStatus')}>
            {t('orders.materialStatuses.' + order.materialStatus)}
          </Descriptions.Item>
          <Descriptions.Item label={t('orders.fields.paymentTerms')}>
            {t('orders.paymentTerms.' + order.paymentTerms)}
          </Descriptions.Item>
          {order.paymentTerms === 'deposit' && (
            <>
              <Descriptions.Item label={t('orders.fields.depositPercent')}>
                {`${order.depositPercent}%`}
              </Descriptions.Item>
              <Descriptions.Item label={t('orders.fields.depositGate')}>
                {t('orders.depositGates.' + order.depositGate)}
              </Descriptions.Item>
            </>
          )}
          <Descriptions.Item label={t('orders.fields.paymentStatus')}>
            {t('orders.paymentStatuses.' + order.paymentStatus)}
          </Descriptions.Item>
          <Descriptions.Item label={t('orders.fields.createdAt')}>
            <DualDate value={order.createdAt.slice(0, 10)} />
          </Descriptions.Item>
          {order.specifications?.description && (
            <Descriptions.Item label={t('orders.fields.description')} span={2}>
              {order.specifications.description}
            </Descriptions.Item>
          )}
        </Descriptions>
      </Card>

      <Card title={t('orders.lines.title')}>
        {desktop ? (
          <div className="responsive-table">
            <Table<OrderLine>
              columns={lineColumns}
              dataSource={order.lines}
              rowKey={(line) => line.id}
              pagination={false}
            />
          </div>
        ) : (
          <div className="order-lines-stack">
            {order.lines.map((line) => (
              <Card key={line.id} size="small">
                <div className="user-card-content">
                  <div className="user-card-heading">
                    <Typography.Text strong>{`${line.lineNo}. ${line.description}`}</Typography.Text>
                    <Tag>{t('orders.lineKinds.' + line.kind)}</Tag>
                  </div>
                  {line.sizeBreakdown && Object.keys(line.sizeBreakdown).length > 0 && (
                    <Space wrap size={4}>
                      {Object.entries(line.sizeBreakdown).map(([size, qty]) => (
                        <Tag key={size}>{`${size}: ${qty}`}</Tag>
                      ))}
                    </Space>
                  )}
                  <dl className="user-details">
                    <dt>{t('orders.lines.quantity')}</dt>
                    <dd>{`${line.quantity} ${line.unit}`}</dd>
                    {showPrices && line.unitPrice !== undefined && (
                      <>
                        <dt>{t('orders.lines.unitPrice')}</dt>
                        <dd><Money value={line.unitPrice} /></dd>
                        <dt>{t('orders.lines.lineTotal')}</dt>
                        <dd><Money value={line.lineTotal} /></dd>
                      </>
                    )}
                  </dl>
                </div>
              </Card>
            ))}
          </div>
        )}
      </Card>

      {showPrices && (
        <Card title={t('orders.quotation')}>
          <Descriptions column={{ xs: 1, md: 3 }}>
            <Descriptions.Item label={t('orders.fields.subtotal')}>
              <Money value={order.subtotal} />
            </Descriptions.Item>
            <Descriptions.Item label={t('orders.fields.discount')}>
              <Money value={order.discount} />
            </Descriptions.Item>
            <Descriptions.Item label={t('orders.fields.totalAmount')}>
              <Typography.Text strong data-testid="order-total">
                <Money value={order.totalAmount} />
              </Typography.Text>
            </Descriptions.Item>
          </Descriptions>
        </Card>
      )}

      <Card title={t('orders.timeline.title')}>
        <div data-testid="order-timeline">
          <Timeline
            items={order.history.map((entry) => ({
              key: entry.id,
              children: (
                <Space direction="vertical" size={2}>
                  <Space wrap size={6}>
                    <StatusBadge status={entry.toStatus} />
                    <Typography.Text strong>
                      {t('orders.actions.' + entry.action, { defaultValue: entry.action })}
                    </Typography.Text>
                    <Typography.Text type="secondary">
                      {t('orders.timeline.by', { actor: entry.actorName })}
                    </Typography.Text>
                  </Space>
                  {entry.note && <Typography.Text>{entry.note}</Typography.Text>}
                  <DualDate value={entry.at.slice(0, 10)} showBoth={false} />
                </Space>
              ),
            }))}
          />
        </div>
      </Card>
    </section>
  );
}
