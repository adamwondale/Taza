import { Alert, Card, Empty, Space, Spin, Table, Tag, Typography } from 'antd';
import type { TableProps } from 'antd';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { listReceivables } from '../../api/billing';
import type { ReceivableItemDto } from '../../api/contracts';
import { DualDate } from '../../components/DualDate';
import { Money } from '../../components/Money';
import { useMediaQuery } from '../../components/useMediaQuery';

export function ReceivablesPage() {
  const { t } = useTranslation();
  const isDesktop = useMediaQuery('(min-width: 992px)');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [items, setItems] = useState<ReceivableItemDto[]>([]);

  useEffect(() => {
    let cancelled = false;
    void (async () => {
      setLoading(true);
      setError(null);
      try {
        const data = await listReceivables();
        if (!cancelled) {
          setItems(data);
        }
      } catch (failure) {
        if (!cancelled) {
          setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
        }
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [t]);

  const columns: NonNullable<TableProps<ReceivableItemDto>['columns']> = [
    {
      title: t('receivables.order'),
      key: 'orderNo',
      render: (_, item) => <Link to={`/orders/${item.orderId}`}>{item.orderNo}</Link>,
    },
    {
      title: t('receivables.client'),
      key: 'clientName',
      render: (_, item) => <Link to={`/clients/${item.clientId}`}>{item.clientName}</Link>,
    },
    {
      title: t('receivables.creditAmount'),
      key: 'creditAmount',
      render: (_, item) => <Money value={item.creditAmount} />,
    },
    {
      title: t('receivables.balance'),
      key: 'balance',
      render: (_, item) => (
        <Typography.Text strong>
          <Money value={item.balance} />
        </Typography.Text>
      ),
    },
    {
      title: t('receivables.dueDate'),
      key: 'dueDate',
      render: (_, item) => <DualDate value={item.dueDate} />,
    },
    {
      title: t('receivables.status'),
      key: 'status',
      render: (_, item) => (
        <Space wrap size={4}>
          <Tag color={item.paymentStatus === 'overdue' || item.isOverdue ? 'error' : 'blue'}>
            {t('orders.paymentStatuses.' + item.paymentStatus)}
          </Tag>
          {(item.paymentStatus === 'overdue' || item.isOverdue) && (
            <Tag color="error">{t('receivables.overdue')}</Tag>
          )}
        </Space>
      ),
    },
  ];

  return (
    <section className="page-stack">
      <div className="page-title">
        <Typography.Title level={1}>{t('receivables.title')}</Typography.Title>
      </div>

      <Card data-testid="receivables-list">
        {loading ? (
          <Spin aria-label={t('common.loading')} />
        ) : error ? (
          <Alert showIcon type="error" message={error} />
        ) : items.length === 0 ? (
          <Empty description={t('receivables.empty')} />
        ) : isDesktop ? (
          <div className="responsive-table">
            <Table<ReceivableItemDto>
              columns={columns}
              dataSource={items}
              rowKey={(item) => item.orderId}
              pagination={false}
            />
          </div>
        ) : (
          <Space direction="vertical" size={10} style={{ width: '100%' }}>
            {items.map((item) => {
              const overdue = item.paymentStatus === 'overdue' || item.isOverdue;
              return (
                <Card key={item.orderId} size="small">
                  <Space direction="vertical" size={6} style={{ width: '100%' }}>
                    <Space wrap style={{ width: '100%', justifyContent: 'space-between' }}>
                      <Link to={`/orders/${item.orderId}`}>
                        <Typography.Text strong>{item.orderNo}</Typography.Text>
                      </Link>
                      <Tag color={overdue ? 'error' : 'blue'}>
                        {overdue ? t('receivables.overdue') : t('orders.paymentStatuses.' + item.paymentStatus)}
                      </Tag>
                    </Space>
                    <Link to={`/clients/${item.clientId}`}>{item.clientName}</Link>
                    <Typography.Text strong>
                      {`${t('receivables.balance')}: `}
                      <Money value={item.balance} />
                    </Typography.Text>
                    <DualDate value={item.dueDate} />
                  </Space>
                </Card>
              );
            })}
          </Space>
        )}
      </Card>
    </section>
  );
}
