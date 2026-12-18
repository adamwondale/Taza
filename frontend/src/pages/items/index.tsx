import { PlusOutlined, RightOutlined } from '@ant-design/icons';
import { useList } from '@refinedev/core';
import type { CrudFilters } from '@refinedev/core';
import { Alert, Button, Input, Select, Space, Tag, Typography } from 'antd';
import type { TableProps } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate } from 'react-router';
import { itemCategories } from '../../api/contracts';
import type { Item } from '../../api/contracts';
import { useSession } from '../../api/session';
import { MobileActionBar } from '../../components/MobileActionBar';
import { Money } from '../../components/Money';
import { ResponsiveList } from '../../components/ResponsiveList';
import { useMediaQuery } from '../../components/useMediaQuery';
import { ItemDrawer } from './ItemDrawer';
import type { ItemFormAction } from './ItemDrawer';

const pageSize = 20;

export function ItemsPage() {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate();
  const { user } = useSession();
  const desktop = useMediaQuery('(min-width: 768px)');
  const canManage = user?.permissions.includes('items.manage') ?? false;
  const canViewPrices = user?.permissions.includes('prices.view') ?? false;
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [category, setCategory] = useState<string>();
  const [action, setAction] = useState<ItemFormAction | null>(null);

  const filters: CrudFilters = [];
  if (search) filters.push({ field: 'q', operator: 'eq', value: search });
  if (category) filters.push({ field: 'category', operator: 'eq', value: category });

  const { query, result } = useList<Item>({
    resource: 'items',
    filters,
    pagination: { currentPage: page, pageSize, mode: 'server' },
    meta: { sessionUser: user?.id },
    queryOptions: { retry: false, gcTime: 0 },
  });

  function formatReorderSummary(item: Item) {
    if (item.locations.length === 0) {
      return '—';
    }
    return item.locations.map((l) => `${l.locationCode}: ${l.reorderLevel}`).join(', ');
  }

  function itemActions(target: Item) {
    return (
      <Space wrap className="user-actions">
        <Link to={`/items/${target.id}`}>
          <Button size="large">{t('items.view')}</Button>
        </Link>
        {canManage && (
          <Button size="large" data-testid="item-edit" onClick={() => setAction({ type: 'edit', target })}>
            {t('items.edit')}
          </Button>
        )}
      </Space>
    );
  }

  const columns: NonNullable<TableProps<Item>['columns']> = [
    {
      title: t('items.code'),
      key: 'code',
      render: (_, target) => (
        <Link to={`/items/${target.id}`}>
          <Typography.Text strong>{target.code}</Typography.Text>
        </Link>
      ),
    },
    {
      title: t('items.nameEn'),
      key: 'name',
      render: (_, target) => (
        <div className="user-name">
          <Typography.Text strong>{i18n.language === 'am' ? target.nameAm : target.nameEn}</Typography.Text>
          <Typography.Text type="secondary">{i18n.language === 'am' ? target.nameEn : target.nameAm}</Typography.Text>
        </div>
      ),
    },
    {
      title: t('items.category'),
      key: 'category',
      render: (_, target) => (
        <Tag>{t('items.categories.' + target.category, { defaultValue: target.category })}</Tag>
      ),
    },
    { title: t('items.unit'), key: 'unit', dataIndex: 'unit' },
    ...(canViewPrices
      ? [{
          title: t('items.standardCost'),
          key: 'standardCost',
          render: (_: unknown, target: Item) => <Money value={target.standardCost} />,
        }]
      : []),
    {
      title: t('items.reorderLevels'),
      key: 'locations',
      render: (_, target) => formatReorderSummary(target),
    },
    {
      title: t('items.status'),
      key: 'active',
      render: (_, target) => (
        <Tag color={target.active ? 'success' : undefined}>
          {t(target.active ? 'items.active' : 'items.inactive')}
        </Tag>
      ),
    },
    { title: t('items.actions'), key: 'actions', render: (_, target) => itemActions(target) },
  ];

  function renderCard(target: Item) {
    return (
      <div className="user-card-content">
        <div className="user-card-heading">
          <Link to={`/items/${target.id}`} className="user-name">
            <Typography.Text strong>{target.code}</Typography.Text>
            <Typography.Text type="secondary">
              {i18n.language === 'am' ? target.nameAm : target.nameEn}
            </Typography.Text>
          </Link>
          <Space>
            <Tag color={target.active ? 'success' : undefined}>
              {t(target.active ? 'items.active' : 'items.inactive')}
            </Tag>
            <Link to={`/items/${target.id}`} aria-label={t('items.view')}>
              <RightOutlined />
            </Link>
          </Space>
        </div>
        <dl className="user-details">
          <dt>{t('items.category')}</dt>
          <dd>{t('items.categories.' + target.category, { defaultValue: target.category })}</dd>
          <dt>{t('items.unit')}</dt>
          <dd>{target.unit}</dd>
          <dt>{t('items.reorderLevels')}</dt>
          <dd>{formatReorderSummary(target)}</dd>
        </dl>
        {itemActions(target)}
      </div>
    );
  }

  const createButton = canManage ? (
    <Button
      data-testid="items-create"
      type="primary"
      size="large"
      block={!desktop}
      icon={<PlusOutlined />}
      onClick={() => setAction({ type: 'create' })}
    >
      {t('items.create')}
    </Button>
  ) : null;

  const total = result.total ?? 0;

  return (
    <section className="page-stack">
      <div className="page-title users-page-heading">
        <Typography.Title level={1}>{t('items.title')}</Typography.Title>
        {desktop && createButton}
      </div>
      <div className="master-filters">
        <Input
          data-testid="items-search"
          aria-label={t('items.search')}
          size="large"
          allowClear
          placeholder={t('items.search')}
          value={search}
          onChange={(event) => { setSearch(event.target.value); setPage(1); }}
        />
        <Select<string>
          aria-label={t('items.category')}
          allowClear
          size="large"
          virtual={false}
          placeholder={t('items.allCategories')}
          options={itemCategories.map((value) => ({ value, label: t('items.categories.' + value) }))}
          value={category}
          onChange={(value) => { setCategory(value); setPage(1); }}
        />
      </div>
      {query.error && <Alert showIcon type="error" message={query.error.message} />}
      <ResponsiveList
        items={result.data}
        columns={columns}
        rowKey={(target) => target.id}
        renderCard={renderCard}
        cardTestId="item-card"
        loading={query.isFetching}
        emptyText={t('items.noItems')}
      />
      {total > pageSize && (
        <Space wrap className="users-pagination">
          <Button size="large" disabled={page <= 1} onClick={() => setPage(page - 1)}>{t('common.previousPage')}</Button>
          <span aria-live="polite">{page}</span>
          <Button size="large" disabled={page * pageSize >= total} onClick={() => setPage(page + 1)}>{t('common.nextPage')}</Button>
        </Space>
      )}
      {!desktop && createButton && <MobileActionBar>{createButton}</MobileActionBar>}
      {action && (
        <ItemDrawer
          action={action}
          close={() => setAction(null)}
          onSaved={(saved, isCreate) => {
            setAction(null);
            if (isCreate) {
              void navigate('/items/' + saved.id);
            } else {
              void query.refetch();
            }
          }}
        />
      )}
    </section>
  );
}
