import { ArrowLeftOutlined, EditOutlined } from '@ant-design/icons';
import { useOne } from '@refinedev/core';
import { Alert, Button, Card, Descriptions, Empty, List, Space, Spin, Tag, Typography } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router';
import type { Item } from '../../api/contracts';
import { useSession } from '../../api/session';
import { Money } from '../../components/Money';
import { ItemDrawer } from './ItemDrawer';

export function ItemShowPage() {
  const { id } = useParams();
  const { t, i18n } = useTranslation();
  const { user } = useSession();
  const canManage = user?.permissions.includes('items.manage') ?? false;
  const canViewPrices = user?.permissions.includes('prices.view') ?? false;
  const [editing, setEditing] = useState(false);

  const { query, result: item } = useOne<Item>({
    resource: 'items',
    id: id ?? '',
    queryOptions: { enabled: !!id, retry: false, gcTime: 0 },
  });

  if (query.isLoading) {
    return <Spin aria-label={t('common.loading')} />;
  }

  if (query.error || !item) {
    return <Alert showIcon type="error" message={query.error?.message ?? t('errors.NOT_FOUND')} />;
  }

  return (
    <section className="page-stack">
      <div className="page-title users-page-heading">
        <div>
          <Link to="/items">
            <Button type="link" icon={<ArrowLeftOutlined />} style={{ paddingInlineStart: 0 }}>
              {t('items.backToList')}
            </Button>
          </Link>
          <Space align="center" wrap>
            <Typography.Title level={1}>{item.code}</Typography.Title>
            <Tag color={item.active ? 'success' : undefined}>
              {t(item.active ? 'items.active' : 'items.inactive')}
            </Tag>
          </Space>
        </div>
        {canManage && (
          <Button data-testid="item-edit" size="large" icon={<EditOutlined />} onClick={() => setEditing(true)}>
            {t('items.edit')}
          </Button>
        )}
      </div>

      <Card title={t('items.details')}>
        <Descriptions column={{ xs: 1, md: 2 }}>
          <Descriptions.Item label={t('items.nameEn')}>{item.nameEn}</Descriptions.Item>
          <Descriptions.Item label={t('items.nameAm')}>{item.nameAm}</Descriptions.Item>
          <Descriptions.Item label={t('items.category')}>
            {t('items.categories.' + item.category, { defaultValue: item.category })}
          </Descriptions.Item>
          <Descriptions.Item label={t('items.unit')}>{item.unit}</Descriptions.Item>
          {canViewPrices && item.standardCost !== undefined && (
            <Descriptions.Item label={t('items.standardCost')}>
              <Money value={item.standardCost} />
            </Descriptions.Item>
          )}
        </Descriptions>
      </Card>

      <Card title={t('items.locations')}>
        {item.locations.length === 0 ? (
          <Empty description={t('items.noItems')} />
        ) : (
          <List
            dataSource={item.locations}
            rowKey={(loc) => loc.locationId}
            renderItem={(loc) => (
              <List.Item data-testid={`item-location-${loc.locationCode}`}>
                <div className="item-location-row">
                  <Space direction="vertical" size={2}>
                    <Typography.Text strong>{loc.locationCode}</Typography.Text>
                    <Typography.Text type="secondary">
                      {i18n.language === 'am' ? loc.locationNameAm : loc.locationNameEn}
                    </Typography.Text>
                  </Space>
                  <Space size="large" wrap>
                    <span>{t('items.reorderLevel')}: <strong>{loc.reorderLevel}</strong></span>
                    <span>{t('items.onHand')}: <strong>{loc.onHand}</strong></span>
                    <span>{t('items.reserved')}: <strong>{loc.reserved}</strong></span>
                  </Space>
                </div>
              </List.Item>
            )}
          />
        )}
      </Card>

      {editing && (
        <ItemDrawer
          action={{ type: 'edit', target: item }}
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
