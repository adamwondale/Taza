import { ArrowLeftOutlined, EditOutlined } from '@ant-design/icons';
import { useOne } from '@refinedev/core';
import { Alert, Button, Card, Descriptions, Empty, Space, Spin, Tag, Typography } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router';
import type { ClientDetail } from '../../api/contracts';
import { useSession } from '../../api/session';
import { Money } from '../../components/Money';
import { ClientDrawer } from './ClientDrawer';

export function ClientShowPage() {
  const { id } = useParams();
  const { t } = useTranslation();
  const { user } = useSession();
  const canManage = user?.permissions.includes('clients.manage') ?? false;
  const [editing, setEditing] = useState(false);

  const { query, result: client } = useOne<ClientDetail>({
    resource: 'clients',
    id: id ?? '',
    queryOptions: { enabled: !!id, retry: false, gcTime: 0 },
  });

  if (query.isLoading) {
    return <Spin aria-label={t('common.loading')} />;
  }

  if (query.error || !client) {
    return <Alert showIcon type="error" message={query.error?.message ?? t('errors.NOT_FOUND')} />;
  }

  return (
    <section className="page-stack">
      <div className="page-title users-page-heading">
        <div>
          <Link to="/clients">
            <Button type="link" icon={<ArrowLeftOutlined />} style={{ paddingInlineStart: 0 }}>
              {t('clients.backToList')}
            </Button>
          </Link>
          <Space align="center" wrap>
            <Typography.Title level={1}>{client.name}</Typography.Title>
            <Tag>{t('clients.types.' + client.type)}</Tag>
          </Space>
        </div>
        {canManage && (
          <Button data-testid="client-edit" size="large" icon={<EditOutlined />} onClick={() => setEditing(true)}>
            {t('clients.edit')}
          </Button>
        )}
      </div>

      <Card title={t('clients.details')}>
        <Descriptions column={{ xs: 1, md: 2 }}>
          <Descriptions.Item label={t('clients.phone')}>{client.phones.join(', ')}</Descriptions.Item>
          {client.contactPerson && (
            <Descriptions.Item label={t('clients.contactPerson')}>{client.contactPerson}</Descriptions.Item>
          )}
          {client.tin && <Descriptions.Item label={t('clients.tin')}>{client.tin}</Descriptions.Item>}
          {client.telegram && <Descriptions.Item label={t('clients.telegram')}>{client.telegram}</Descriptions.Item>}
          {client.whatsApp && <Descriptions.Item label={t('clients.whatsApp')}>{client.whatsApp}</Descriptions.Item>}
          {client.email && <Descriptions.Item label={t('clients.email')}>{client.email}</Descriptions.Item>}
          {client.address && <Descriptions.Item label={t('clients.address')}>{client.address}</Descriptions.Item>}
          {client.creditLimit !== null && client.creditLimit !== undefined && (
            <Descriptions.Item label={t('clients.creditLimit')}>
              <Money value={client.creditLimit} />
            </Descriptions.Item>
          )}
          {client.notes && <Descriptions.Item label={t('clients.notes')}>{client.notes}</Descriptions.Item>}
        </Descriptions>
      </Card>

      {client.totalBilled !== undefined && client.totalBilled !== null && (
        <Card title={t('billing.clientSummary')}>
          <Descriptions column={{ xs: 1, sm: 2, md: 4 }}>
            <Descriptions.Item label={t('billing.clientBilled')}>
              <Typography.Text strong data-testid="client-billed">
                <Money value={client.totalBilled} />
              </Typography.Text>
            </Descriptions.Item>
            <Descriptions.Item label={t('billing.clientPaid')}>
              <Typography.Text strong data-testid="client-paid">
                <Money value={client.totalPaid ?? 0} />
              </Typography.Text>
            </Descriptions.Item>
            <Descriptions.Item label={t('billing.clientOutstanding')}>
              <Typography.Text strong data-testid="client-outstanding">
                <Money value={client.outstanding ?? 0} />
              </Typography.Text>
            </Descriptions.Item>
            <Descriptions.Item label={t('billing.clientCreditExposure')}>
              <Typography.Text strong data-testid="client-credit-exposure">
                <Money value={client.creditExposure ?? 0} />
                {client.creditLimit !== null && client.creditLimit !== undefined && (
                  <>
                    {' / '}
                    <Money value={client.creditLimit} />
                  </>
                )}
              </Typography.Text>
            </Descriptions.Item>
          </Descriptions>
        </Card>
      )}

      <Card title={t('clients.orders')}>
        {client.orders.length === 0 ? (
          <Empty description={t('clients.noOrders')} />
        ) : null}
      </Card>

      {editing && (
        <ClientDrawer
          action={{ type: 'edit', target: client }}
          close={() => setEditing(false)}
          onSaved={() => {
            setEditing(false);
            void query.refetch();
          }}
        />
      )}
    </section>
  );
}
