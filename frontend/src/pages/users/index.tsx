import { PlusOutlined } from '@ant-design/icons';
import { useList } from '@refinedev/core';
import type { CrudFilters } from '@refinedev/core';
import { Alert, Button, Input, Select, Space, Tag, Typography } from 'antd';
import type { TableProps } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { roles } from '../../api/contracts';
import type { Role, User } from '../../api/contracts';
import { useSession } from '../../api/session';
import { MobileActionBar } from '../../components/MobileActionBar';
import { ResponsiveList } from '../../components/ResponsiveList';
import { useMediaQuery } from '../../components/useMediaQuery';
import { UserDrawer } from './UserDrawer';
import type { UserAction } from './UserDrawer';

const pageSize = 20;

export function UsersPage() {
  const { t } = useTranslation();
  const { user } = useSession();
  const desktop = useMediaQuery('(min-width: 768px)');
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [role, setRole] = useState<Role>();
  const [status, setStatus] = useState<'true' | 'false'>();
  const [action, setAction] = useState<UserAction | null>(null);
  const filters: CrudFilters = [];
  if (search) filters.push({ field: 'q', operator: 'eq', value: search });
  if (role) filters.push({ field: 'role', operator: 'eq', value: role });
  if (status) filters.push({ field: 'isActive', operator: 'eq', value: status });
  const { query, result } = useList<User>({
    resource: 'users',
    filters,
    pagination: { currentPage: page, pageSize, mode: 'server' },
    meta: { sessionUser: user?.id },
    queryOptions: { retry: false, gcTime: 0 },
  });

  function userActions(target: User) {
    return (
      <Space wrap className="user-actions">
        <Button size="large" data-testid="user-edit" onClick={() => setAction({ type: 'edit', target })}>
          {t('users.edit')}
        </Button>
        <Button size="large" data-testid="user-reset-password" onClick={() => setAction({ type: 'reset', target })}>
          {t('users.resetPassword')}
        </Button>
        {target.isActive && (
          <Button danger size="large" data-testid="user-deactivate" onClick={() => setAction({ type: 'deactivate', target })}>
            {t('users.deactivate')}
          </Button>
        )}
      </Space>
    );
  }

  const statusTag = (target: User) => (
    <Tag color={target.isActive ? 'success' : undefined}>
      {t(target.isActive ? 'users.active' : 'users.inactive')}
    </Tag>
  );

  const columns: NonNullable<TableProps<User>['columns']> = [
    {
      title: t('users.name'),
      key: 'name',
      render: (_, target) => (
        <div className="user-name">
          <Typography.Text strong>{target.name}</Typography.Text>
          <Typography.Text type="secondary">{target.userName}</Typography.Text>
        </div>
      ),
    },
    { title: t('users.role'), key: 'role', render: (_, target) => t('roles.' + target.role) },
    { title: t('users.floor'), key: 'floor', dataIndex: 'floor' },
    { title: t('users.status'), key: 'status', render: (_, target) => statusTag(target) },
    { title: t('users.actions'), key: 'actions', render: (_, target) => userActions(target) },
  ];

  function renderCard(target: User) {
    return (
      <div className="user-card-content">
        <div className="user-card-heading">
          <div className="user-name">
            <Typography.Text strong>{target.name}</Typography.Text>
            <Typography.Text type="secondary">{target.userName}</Typography.Text>
          </div>
          {statusTag(target)}
        </div>
        <dl className="user-details">
          <dt>{t('users.role')}</dt><dd>{t('roles.' + target.role)}</dd>
          <dt>{t('users.floor')}</dt><dd>{target.floor}</dd>
        </dl>
        {userActions(target)}
      </div>
    );
  }

  const createButton = (
    <Button
      data-testid="users-create"
      type="primary"
      size="large"
      block={!desktop}
      icon={<PlusOutlined />}
      onClick={() => setAction({ type: 'create' })}
    >
      {t('users.create')}
    </Button>
  );
  const total = result.total ?? 0;

  return (
    <section className="page-stack">
      <div className="page-title users-page-heading">
        <Typography.Title level={1}>{t('users.title')}</Typography.Title>
        {desktop && createButton}
      </div>
      <div className="users-filters">
        <Input.Search
          aria-label={t('users.search')}
          size="large"
          allowClear
          placeholder={t('users.search')}
          onSearch={(value) => { setSearch(value.trim()); setPage(1); }}
        />
        <Select<Role>
          aria-label={t('users.role')}
          allowClear
          size="large"
          virtual={false}
          placeholder={t('users.allRoles')}
          options={roles.map((value) => ({ value, label: t('roles.' + value) }))}
          value={role}
          onChange={(value) => { setRole(value); setPage(1); }}
        />
        <Select<'true' | 'false'>
          aria-label={t('users.status')}
          allowClear
          size="large"
          virtual={false}
          placeholder={t('users.allStatuses')}
          options={[
            { value: 'true', label: t('users.active') },
            { value: 'false', label: t('users.inactive') },
          ]}
          value={status}
          onChange={(value) => { setStatus(value); setPage(1); }}
        />
      </div>
      {query.error && <Alert showIcon type="error" message={query.error.message} />}
      <ResponsiveList
        items={result.data}
        columns={columns}
        rowKey={(target) => target.id}
        renderCard={renderCard}
        cardTestId="user-card"
        loading={query.isFetching}
        emptyText={t('users.noUsers')}
      />
      {total > pageSize && (
        <Space wrap className="users-pagination">
          <Button size="large" disabled={page <= 1} onClick={() => setPage(page - 1)}>{t('common.previousPage')}</Button>
          <span aria-live="polite">{page}</span>
          <Button size="large" disabled={page * pageSize >= total} onClick={() => setPage(page + 1)}>{t('common.nextPage')}</Button>
        </Space>
      )}
      {!desktop && <MobileActionBar>{createButton}</MobileActionBar>}
      {action && (
        <UserDrawer
          action={action}
          close={() => setAction(null)}
          onSaved={() => { void query.refetch(); }}
        />
      )}
    </section>
  );
}
