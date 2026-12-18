import { ArrowLeftOutlined } from '@ant-design/icons';
import { useOne } from '@refinedev/core';
import { Alert, Button, Spin, Typography } from 'antd';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router';
import type { OrderDetail } from '../../api/contracts';
import { OrderForm } from './OrderForm';

export function OrderEditPage() {
  const { id } = useParams();
  const { t } = useTranslation();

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

  if (order.status !== 'pendingReview') {
    return <Alert showIcon type="warning" message={t('errors.ORDER_LOCKED')} />;
  }

  return (
    <section className="page-stack">
      <div className="page-title">
        <Link to={`/orders/${order.id}`}>
          <Button type="link" icon={<ArrowLeftOutlined />} style={{ paddingInlineStart: 0 }}>
            {order.orderNo}
          </Button>
        </Link>
        <Typography.Title level={1}>{t('orders.edit')}</Typography.Title>
      </div>
      <OrderForm order={order} />
    </section>
  );
}
