import { RightOutlined, UserAddOutlined } from '@ant-design/icons';
import { Alert, App as AntApp, Button, Space, Tabs, Tag, Typography } from 'antd';
import type { TableProps } from 'antd';
import { useCallback, useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import type { DesignQueueFilter, DesignQueueItem } from '../../api/contracts';
import { listDesignQueue, selfAssignOrder } from '../../api/orders';
import { useSession } from '../../api/session';
import { DualDate } from '../../components/DualDate';
import { ResponsiveList } from '../../components/ResponsiveList';

export function DesignQueuePage() {
  const { t } = useTranslation();
  const { message } = AntApp.useApp();
  const { user } = useSession();
  const isDesigner = user?.role === 'designer';

  const [filter, setFilter] = useState<DesignQueueFilter>(() => (isDesigner ? 'me' : 'all'));
  const [items, setItems] = useState<DesignQueueItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [assigningId, setAssigningId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const activeFilterRef = useRef<DesignQueueFilter>(filter);
  const requestSeqRef = useRef(0);

  activeFilterRef.current = filter;

  const loadQueue = useCallback(async (activeFilter: DesignQueueFilter) => {
    const seq = ++requestSeqRef.current;
    setLoading(true);
    setError(null);
    try {
      const data = await listDesignQueue(activeFilter);
      if (seq === requestSeqRef.current) {
        setItems(data);
      }
    } catch (failure) {
      if (seq === requestSeqRef.current) {
        setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
      }
    } finally {
      if (seq === requestSeqRef.current) {
        setLoading(false);
      }
    }
  }, [t]);

  useEffect(() => {
    void loadQueue(filter);
  }, [filter, loadQueue]);

  async function handleSelfAssign(orderId: string) {
    setAssigningId(orderId);
    setError(null);
    try {
      await selfAssignOrder(orderId);
      void message.success(t('designQueue.selfAssigned'));
      await loadQueue(activeFilterRef.current);
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setAssigningId(null);
    }
  }

  const columns: NonNullable<TableProps<DesignQueueItem>['columns']> = [
    {
      title: t('orders.fields.orderNo'),
      key: 'orderNo',
      render: (_, item) => (
        <Link to={`/orders/${item.id}`}>
          <Typography.Text strong>{item.orderNo}</Typography.Text>
        </Link>
      ),
    },
    {
      title: t('orders.fields.title'),
      key: 'title',
      render: (_, item) => (
        <div className="user-name">
          <Link to={`/orders/${item.id}`}>
            <Typography.Text strong>{item.title}</Typography.Text>
          </Link>
          <Typography.Text type="secondary">{item.clientName}</Typography.Text>
        </div>
      ),
    },
    {
      title: t('orders.fields.category'),
      key: 'category',
      render: (_, item) => <Tag>{t('orders.categories.' + item.category)}</Tag>,
    },
    {
      title: t('orders.fields.deadline'),
      key: 'deadline',
      render: (_, item) => <DualDate value={item.deadline} showBoth={false} />,
    },
    {
      title: t('designQueue.revisions'),
      key: 'revisions',
      render: (_, item) => (
        <div className="user-name">
          <Typography.Text strong>{item.designRevisions}</Typography.Text>
          {item.latestRevisionNotes && (
            <Typography.Text type="secondary">{item.latestRevisionNotes}</Typography.Text>
          )}
        </div>
      ),
    },
    {
      title: t('designQueue.assignedTo'),
      key: 'assignedDesigner',
      render: (_, item) => (
        <Typography.Text>
          {item.assignedDesignerName ?? t('designQueue.unassigned')}
        </Typography.Text>
      ),
    },
    {
      title: t('orders.actions.title'),
      key: 'actions',
      render: (_, item) => (
        <Space wrap>
          {isDesigner && !item.assignedDesignerId && (
            <Button
              type="primary"
              size="large"
              icon={<UserAddOutlined />}
              data-testid="self-assign"
              loading={assigningId === item.id}
              onClick={() => void handleSelfAssign(item.id)}
            >
              {t('designQueue.selfAssign')}
            </Button>
          )}
          <Link to={`/orders/${item.id}`}>
            <Button size="large">{t('designQueue.viewOrder')}</Button>
          </Link>
        </Space>
      ),
    },
  ];

  function renderCard(item: DesignQueueItem) {
    return (
      <div className="user-card-content">
        <div className="user-card-heading">
          <Link to={`/orders/${item.id}`} className="user-name">
            <Typography.Text strong>{item.orderNo}</Typography.Text>
            <Typography.Text strong>{item.title}</Typography.Text>
            <Typography.Text type="secondary">{item.clientName}</Typography.Text>
          </Link>
          <Link to={`/orders/${item.id}`} aria-label={t('designQueue.viewOrder')}>
            <RightOutlined />
          </Link>
        </div>

        <Space wrap size={6}>
          <Tag>{t('orders.categories.' + item.category)}</Tag>
          <Tag>{t('orders.priorities.' + item.priority)}</Tag>
        </Space>

        <dl className="user-details">
          <dt>{t('orders.fields.deadline')}</dt>
          <dd><DualDate value={item.deadline} showBoth={false} /></dd>
          <dt>{t('designQueue.assignedTo')}</dt>
          <dd>{item.assignedDesignerName ?? t('designQueue.unassigned')}</dd>
          <dt>{t('designQueue.revisions')}</dt>
          <dd>{item.designRevisions}</dd>
          {item.latestRevisionNotes && (
            <>
              <dt>{t('designQueue.revisionNotes')}</dt>
              <dd>{item.latestRevisionNotes}</dd>
            </>
          )}
        </dl>

        {isDesigner && !item.assignedDesignerId && (
          <Button
            type="primary"
            size="large"
            block
            icon={<UserAddOutlined />}
            data-testid="self-assign"
            loading={assigningId === item.id}
            onClick={() => void handleSelfAssign(item.id)}
          >
            {t('designQueue.selfAssign')}
          </Button>
        )}
      </div>
    );
  }

  return (
    <section className="page-stack" data-testid="design-queue">
      <div className="page-title users-page-heading">
        <Typography.Title level={1}>{t('designQueue.title')}</Typography.Title>
      </div>

      <Tabs
        activeKey={filter}
        onChange={(key) => setFilter(key as DesignQueueFilter)}
        items={[
          {
            key: 'me',
            label: <span data-testid="design-queue-tab-mine">{t('designQueue.tabs.mine')}</span>,
          },
          {
            key: 'unassigned',
            label: <span data-testid="design-queue-tab-unassigned">{t('designQueue.tabs.unassigned')}</span>,
          },
          {
            key: 'all',
            label: <span data-testid="design-queue-tab-all">{t('designQueue.tabs.all')}</span>,
          },
        ]}
      />

      {error && <Alert showIcon type="error" message={error} />}

      <ResponsiveList
        items={items}
        columns={columns}
        rowKey={(item) => item.id}
        renderCard={renderCard}
        cardTestId="design-queue-card"
        loading={loading}
        emptyText={t('designQueue.empty')}
      />
    </section>
  );
}
