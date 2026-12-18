import { PlusOutlined, RightOutlined } from '@ant-design/icons';
import { useList } from '@refinedev/core';
import type { CrudFilters } from '@refinedev/core';
import {
  Alert,
  Button,
  Card,
  Empty,
  Input,
  Segmented,
  Select,
  Space,
  Switch,
  Tag,
  Typography,
} from 'antd';
import type { TableProps } from 'antd';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { orderCategories, orderStatuses } from '../../api/contracts';
import type { Order, OrderCategory, OrderStatus } from '../../api/contracts';
import { useSession } from '../../api/session';
import { DualDate } from '../../components/DualDate';
import { MobileActionBar } from '../../components/MobileActionBar';
import { Money } from '../../components/Money';
import { ResponsiveList } from '../../components/ResponsiveList';
import { StatusBadge } from '../../components/StatusBadge';
import { useMediaQuery } from '../../components/useMediaQuery';

const listPageSize = 20;
const boardPageSize = 100;

export function OrdersPage() {
  const { t } = useTranslation();
  const { user } = useSession();
  const desktop = useMediaQuery('(min-width: 768px)');
  const canCreate = user?.permissions.includes('orders.create') ?? false;
  const canViewPrices = user?.permissions.includes('prices.view') ?? false;

  const [view, setView] = useState<'list' | 'board'>('list');
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [category, setCategory] = useState<OrderCategory>();
  const [status, setStatus] = useState<OrderStatus>();
  const [overdueOnly, setOverdueOnly] = useState(false);
  const [boardStatus, setBoardStatus] = useState<OrderStatus>('pendingReview');

  const filters: CrudFilters = [];
  if (search.trim()) filters.push({ field: 'q', operator: 'eq', value: search.trim() });
  if (category) filters.push({ field: 'category', operator: 'eq', value: category });
  if (view === 'list' && status) filters.push({ field: 'status', operator: 'eq', value: status });
  if (overdueOnly) filters.push({ field: 'overdue', operator: 'eq', value: true });

  const pageSize = view === 'board' ? boardPageSize : listPageSize;

  const { query, result } = useList<Order>({
    resource: 'orders',
    filters,
    pagination: { currentPage: view === 'board' ? 1 : page, pageSize, mode: 'server' },
    meta: { sessionUser: user?.id },
    queryOptions: { retry: false, gcTime: 0 },
  });

  const ordersByStatus = useMemo(() => {
    const grouped = new Map<OrderStatus, Order[]>();
    for (const s of orderStatuses) {
      grouped.set(s, []);
    }
    for (const order of result.data) {
      const bucket = grouped.get(order.status);
      if (bucket) {
        bucket.push(order);
      }
    }
    return grouped;
  }, [result.data]);

  const columns: NonNullable<TableProps<Order>['columns']> = [
    {
      title: t('orders.fields.orderNo'),
      key: 'orderNo',
      render: (_, order) => (
        <Space wrap size={4}>
          <Link to={`/orders/${order.id}`}>
            <Typography.Text strong>{order.orderNo}</Typography.Text>
          </Link>
          {order.isOverdue && (
            <Tag color="error" data-testid="order-overdue-tag">
              {t('orders.overdue')}
            </Tag>
          )}
        </Space>
      ),
    },
    {
      title: t('orders.fields.title'),
      key: 'title',
      render: (_, order) => (
        <div className="user-name">
          <Link to={`/orders/${order.id}`}>
            <Typography.Text strong>{order.title}</Typography.Text>
          </Link>
          <Typography.Text type="secondary">{order.clientName}</Typography.Text>
        </div>
      ),
    },
    {
      title: t('orders.fields.category'),
      key: 'category',
      render: (_, order) => (
        <Tag data-testid="order-category">{t('orders.categories.' + order.category)}</Tag>
      ),
    },
    {
      title: t('orders.fields.status'),
      key: 'status',
      render: (_, order) => <StatusBadge status={order.status} />,
    },
    {
      title: t('orders.fields.deadline'),
      key: 'deadline',
      render: (_, order) => <DualDate value={order.deadline} showBoth={false} />,
    },
    ...(canViewPrices
      ? [{
          title: t('orders.fields.totalAmount'),
          key: 'totalAmount',
          render: (_: unknown, order: Order) =>
            order.totalAmount !== undefined ? (
              <span data-testid="order-total">
                <Money value={order.totalAmount} />
              </span>
            ) : null,
        }]
      : []),
    {
      title: t('orders.actions.title'),
      key: 'actions',
      render: (_, order) => (
        <Link to={`/orders/${order.id}`}>
          <Button size="large">{t('orders.view')}</Button>
        </Link>
      ),
    },
  ];

  function renderOrderCardContent(order: Order) {
    return (
      <div className="user-card-content">
        <div className="user-card-heading">
          <Link to={`/orders/${order.id}`} className="user-name">
            <Typography.Text strong>{order.orderNo}</Typography.Text>
            <Typography.Text strong>{order.title}</Typography.Text>
            <Typography.Text type="secondary">{order.clientName}</Typography.Text>
          </Link>
          <Space wrap>
            <StatusBadge status={order.status} />
            <Link to={`/orders/${order.id}`} aria-label={t('orders.view')}>
              <RightOutlined />
            </Link>
          </Space>
        </div>
        <Space wrap size={6}>
          <Tag data-testid="order-category">{t('orders.categories.' + order.category)}</Tag>
          {order.isOverdue && (
            <Tag color="error" data-testid="order-overdue-tag">
              {t('orders.overdue')}
            </Tag>
          )}
        </Space>
        <dl className="user-details">
          <dt>{t('orders.fields.deadline')}</dt>
          <dd><DualDate value={order.deadline} showBoth={false} /></dd>
          {order.totalAmount !== undefined && (
            <>
              <dt>{t('orders.fields.totalAmount')}</dt>
              <dd data-testid="order-total"><Money value={order.totalAmount} /></dd>
            </>
          )}
        </dl>
      </div>
    );
  }

  const createButton = canCreate ? (
    <Link to="/orders/create" style={desktop ? undefined : { display: 'block', width: '100%' }}>
      <Button
        data-testid="orders-create"
        type="primary"
        size="large"
        block={!desktop}
        icon={<PlusOutlined />}
      >
        {t('orders.create')}
      </Button>
    </Link>
  ) : null;

  const total = result.total ?? 0;

  return (
    <section className="page-stack">
      <div className="page-title users-page-heading">
        <Typography.Title level={1}>{t('orders.title')}</Typography.Title>
        <Space wrap>
          <Segmented<'list' | 'board'>
            data-testid="orders-view-toggle"
            size="large"
            value={view}
            onChange={(value) => { setView(value); setPage(1); }}
            options={[
              { value: 'list', label: t('orders.views.list') },
              { value: 'board', label: t('orders.views.board') },
            ]}
          />
          {desktop && createButton}
        </Space>
      </div>

      <div className="orders-filters">
        <Input
          data-testid="orders-search"
          aria-label={t('orders.search')}
          size="large"
          allowClear
          placeholder={t('orders.search')}
          value={search}
          onChange={(event) => { setSearch(event.target.value); setPage(1); }}
        />
        <Select<OrderCategory>
          data-testid="orders-filter-category"
          aria-label={t('orders.fields.category')}
          allowClear
          size="large"
          virtual={false}
          placeholder={t('orders.allCategories')}
          options={orderCategories.map((value) => ({ value, label: t('orders.categories.' + value) }))}
          value={category}
          onChange={(value) => { setCategory(value); setPage(1); }}
        />
        {view === 'list' && (
          <Select<OrderStatus>
            data-testid="orders-filter-status"
            aria-label={t('orders.fields.status')}
            allowClear
            size="large"
            virtual={false}
            placeholder={t('orders.allStatuses')}
            options={orderStatuses.map((value) => ({ value, label: t('orders.statuses.' + value) }))}
            value={status}
            onChange={(value) => { setStatus(value); setPage(1); }}
          />
        )}
        <label className="orders-overdue-toggle">
          <Switch
            data-testid="orders-filter-overdue"
            checked={overdueOnly}
            onChange={(checked) => { setOverdueOnly(checked); setPage(1); }}
          />
          <Typography.Text>{t('orders.overdueOnly')}</Typography.Text>
        </label>
      </div>

      {query.error && <Alert showIcon type="error" message={query.error.message} />}

      {view === 'list' ? (
        <>
          <ResponsiveList
            items={result.data}
            columns={columns}
            rowKey={(order) => order.id}
            renderCard={renderOrderCardContent}
            cardTestId="order-card"
            loading={query.isFetching}
            emptyText={t('orders.noOrders')}
          />
          {total > listPageSize && (
            <Space wrap className="users-pagination">
              <Button size="large" disabled={page <= 1} onClick={() => setPage(page - 1)}>
                {t('common.previousPage')}
              </Button>
              <span aria-live="polite">{page}</span>
              <Button size="large" disabled={page * listPageSize >= total} onClick={() => setPage(page + 1)}>
                {t('common.nextPage')}
              </Button>
            </Space>
          )}
        </>
      ) : (
        <div data-testid="orders-board" className="orders-board">
          {desktop ? (
            <div className="orders-board-scroll">
              {orderStatuses.map((s) => {
                const columnOrders = ordersByStatus.get(s) ?? [];
                return (
                  <div
                    key={s}
                    data-testid={`orders-board-column-${s}`}
                    className="orders-board-column"
                  >
                    <div className="orders-board-column-header">
                      <StatusBadge status={s} />
                      <Typography.Text type="secondary">{columnOrders.length}</Typography.Text>
                    </div>
                    <div className="orders-board-column-cards">
                      {columnOrders.length === 0 ? (
                        <Typography.Text type="secondary">{t('orders.noOrders')}</Typography.Text>
                      ) : (
                        columnOrders.map((order) => (
                          <Card key={order.id} size="small" data-testid="order-card">
                            {renderOrderCardContent(order)}
                          </Card>
                        ))
                      )}
                    </div>
                  </div>
                );
              })}
            </div>
          ) : (
            <div className="orders-board-mobile">
              <div className="orders-board-segments">
                <Segmented<OrderStatus>
                  size="large"
                  value={boardStatus}
                  onChange={(value) => setBoardStatus(value)}
                  options={orderStatuses.map((s) => ({
                    value: s,
                    label: `${t('orders.statuses.' + s)} (${(ordersByStatus.get(s) ?? []).length})`,
                  }))}
                />
              </div>
              <div className="orders-board-column-cards">
                {(ordersByStatus.get(boardStatus) ?? []).length === 0 ? (
                  <Empty description={t('orders.noOrders')} />
                ) : (
                  (ordersByStatus.get(boardStatus) ?? []).map((order) => (
                    <Card key={order.id} size="small" data-testid="order-card">
                      {renderOrderCardContent(order)}
                    </Card>
                  ))
                )}
              </div>
            </div>
          )}
        </div>
      )}

      {!desktop && createButton && <MobileActionBar>{createButton}</MobileActionBar>}
    </section>
  );
}
