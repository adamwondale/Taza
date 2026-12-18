import { PlusOutlined, RightOutlined } from '@ant-design/icons';
import { useList } from '@refinedev/core';
import type { CrudFilters } from '@refinedev/core';
import { Alert, Button, Input, Select, Space, Tag, Typography } from 'antd';
import type { TableProps } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate } from 'react-router';
import { clientTypes } from '../../api/contracts';
import type { Client, ClientType } from '../../api/contracts';
import { useSession } from '../../api/session';
import { MobileActionBar } from '../../components/MobileActionBar';
import { ResponsiveList } from '../../components/ResponsiveList';
import { useMediaQuery } from '../../components/useMediaQuery';
import { ClientDrawer } from './ClientDrawer';
import type { ClientFormAction } from './ClientDrawer';

const pageSize = 20;

export function ClientsPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { user } = useSession();
  const desktop = useMediaQuery('(min-width: 768px)');
  const canManage = user?.permissions.includes('clients.manage') ?? false;
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [type, setType] = useState<ClientType>();
  const [action, setAction] = useState<ClientFormAction | null>(null);

  const filters: CrudFilters = [];
  if (search) filters.push({ field: 'q', operator: 'eq', value: search });
  if (type) filters.push({ field: 'type', operator: 'eq', value: type });

  const { query, result } = useList<Client>({
    resource: 'clients',
    filters,
    pagination: { currentPage: page, pageSize, mode: 'server' },
    meta: { sessionUser: user?.id },
    queryOptions: { retry: false, gcTime: 0 },
  });

  function clientActions(target: Client) {
    return (
      <Space wrap className="user-actions">
        <Link to={`/clients/${target.id}`}>
          <Button size="large">{t('clients.view')}</Button>
        </Link>
        {canManage && (
          <Button size="large" data-testid="client-edit" onClick={() => setAction({ type: 'edit', target })}>
            {t('clients.edit')}
          </Button>
        )}
      </Space>
    );
  }

  const columns: NonNullable<TableProps<Client>['columns']> = [
    {
      title: t('clients.name'),
      key: 'name',
      render: (_, target) => (
        <div className="user-name">
          <Link to={`/clients/${target.id}`}>
            <Typography.Text strong>{target.name}</Typography.Text>
          </Link>
          {target.contactPerson && <Typography.Text type="secondary">{target.contactPerson}</Typography.Text>}
        </div>
      ),
    },
    {
      title: t('clients.type'),
      key: 'type',
      render: (_, target) => <Tag>{t('clients.types.' + target.type)}</Tag>,
    },
    {
      title: t('clients.phone'),
      key: 'phones',
      render: (_, target) => target.phones.join(', '),
    },
    { title: t('clients.tin'), key: 'tin', dataIndex: 'tin' },
    { title: t('clients.actions'), key: 'actions', render: (_, target) => clientActions(target) },
  ];

  function renderCard(target: Client) {
    return (
      <div className="user-card-content">
        <div className="user-card-heading">
          <Link to={`/clients/${target.id}`} className="user-name">
            <Typography.Text strong>{target.name}</Typography.Text>
            <Typography.Text type="secondary">{target.phones.join(', ')}</Typography.Text>
          </Link>
          <Space>
            <Tag>{t('clients.types.' + target.type)}</Tag>
            <Link to={`/clients/${target.id}`} aria-label={t('clients.view')}>
              <RightOutlined />
            </Link>
          </Space>
        </div>
        {target.tin && (
          <dl className="user-details">
            <dt>{t('clients.tin')}</dt><dd>{target.tin}</dd>
          </dl>
        )}
        {clientActions(target)}
      </div>
    );
  }

  const createButton = canManage ? (
    <Button
      data-testid="clients-create"
      type="primary"
      size="large"
      block={!desktop}
      icon={<PlusOutlined />}
      onClick={() => setAction({ type: 'create' })}
    >
      {t('clients.create')}
    </Button>
  ) : null;

  const total = result.total ?? 0;

  return (
    <section className="page-stack">
      <div className="page-title users-page-heading">
        <Typography.Title level={1}>{t('clients.title')}</Typography.Title>
        {desktop && createButton}
      </div>
      <div className="master-filters">
        <Input
          data-testid="clients-search"
          aria-label={t('clients.search')}
          size="large"
          allowClear
          placeholder={t('clients.search')}
          value={search}
          onChange={(event) => { setSearch(event.target.value); setPage(1); }}
        />
        <Select<ClientType>
          aria-label={t('clients.type')}
          allowClear
          size="large"
          virtual={false}
          placeholder={t('clients.allTypes')}
          options={clientTypes.map((value) => ({ value, label: t('clients.types.' + value) }))}
          value={type}
          onChange={(value) => { setType(value); setPage(1); }}
        />
      </div>
      {query.error && <Alert showIcon type="error" message={query.error.message} />}
      <ResponsiveList
        items={result.data}
        columns={columns}
        rowKey={(target) => target.id}
        renderCard={renderCard}
        cardTestId="client-card"
        loading={query.isFetching}
        emptyText={t('clients.noClients')}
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
        <ClientDrawer
          action={action}
          close={() => setAction(null)}
          onSaved={(saved, isCreate) => {
            setAction(null);
            if (isCreate) {
              void navigate('/clients/' + saved.id);
            } else {
              void query.refetch();
            }
          }}
        />
      )}
    </section>
  );
}
