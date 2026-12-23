import { useInvalidate } from '@refinedev/core';
import {
  Alert,
  App as AntApp,
  Card,
  Descriptions,
  Empty,
  Space,
  Switch,
  Table,
  Tag,
  Typography,
} from 'antd';
import type { TableProps } from 'antd';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { OrderDetail, StoredFile } from '../api/contracts';
import { fetchFileBlob } from '../api/files';
import { useSession } from '../api/session';
import type { ProductionTicketStatus, TicketSummaryDto } from '../api/tickets';
import { updateSampleRequired } from '../api/tickets';
import { useMediaQuery } from './useMediaQuery';

const preDesignApprovedStatuses = new Set([
  'pendingReview',
  'designInProgress',
  'proofUploaded',
  'awaitingDesignApproval',
  'onHold',
]);

function ticketStatusColor(status: ProductionTicketStatus): string {
  switch (status) {
    case 'queued':
      return 'default';
    case 'inProgress':
      return 'processing';
    case 'paused':
      return 'warning';
    case 'ready':
      return 'success';
    case 'completed':
      return 'green';
    case 'closed':
      return 'default';
  }
}

function SamplePhotoThumb({ file }: { file: StoredFile }) {
  const [src, setSrc] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    let objectUrl: string | null = null;

    fetchFileBlob(file.id, file.hasThumbnail)
      .then((blob) => {
        if (cancelled) {
          return;
        }
        objectUrl = URL.createObjectURL(blob);
        setSrc(objectUrl);
      })
      .catch(() => {
        if (!cancelled) {
          setSrc(null);
        }
      });

    return () => {
      cancelled = true;
      if (objectUrl) {
        URL.revokeObjectURL(objectUrl);
      }
    };
  }, [file.id, file.hasThumbnail]);

  if (!src) {
    return null;
  }

  return (
    <img
      src={src}
      alt={file.name}
      style={{
        width: 72,
        height: 72,
        objectFit: 'cover',
        borderRadius: 6,
        border: '1px solid #d9d9d9',
      }}
    />
  );
}

export function OrderSamplesPanel({
  order,
  onOrderUpdated,
}: {
  order: OrderDetail;
  onOrderUpdated: () => void;
}) {
  const { t } = useTranslation();
  const { message } = AntApp.useApp();
  const invalidate = useInvalidate();
  const { user } = useSession();
  const wide = useMediaQuery('(min-width: 992px)');
  const [toggling, setToggling] = useState(false);

  const canCreate = user?.permissions.includes('orders.create') ?? false;
  const canToggleSampleRequired = canCreate && preDesignApprovedStatuses.has(order.status);

  const tickets = order.sampleTickets ?? [];
  const linesById = new Map(order.lines.map((l) => [l.id, l]));
  const allPhotos: StoredFile[] = [];
  const seenPhotoIds = new Set<string>();
  for (const ticket of tickets) {
    for (const photo of ticket.samplePhotos ?? []) {
      if (!seenPhotoIds.has(photo.id)) {
        seenPhotoIds.add(photo.id);
        allPhotos.push(photo);
      }
    }
  }

  async function handleToggleSampleRequired(checked: boolean) {
    setToggling(true);
    try {
      await updateSampleRequired(order.id, checked, order.rowVersion);
      void message.success(t('orders.sample.updated'));
      await invalidate({
        resource: 'orders',
        invalidates: ['list', 'detail'],
        id: order.id,
      });
      onOrderUpdated();
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setToggling(false);
    }
  }

  const columns: NonNullable<TableProps<TicketSummaryDto>['columns']> = [
    {
      title: t('orders.lines.description'),
      key: 'line',
      render: (_, ticket) => linesById.get(ticket.orderLineId)?.description ?? ticket.orderLineId,
    },
    {
      title: t('users.floor'),
      key: 'floor',
      render: (_, ticket) => (
        <Tag color="blue">{t('orders.sample.floor', { floor: ticket.floor })}</Tag>
      ),
    },
    {
      title: t('orders.fields.status'),
      key: 'status',
      render: (_, ticket) => (
        <Tag color={ticketStatusColor(ticket.status)}>{t('floor.status.' + ticket.status)}</Tag>
      ),
    },
    {
      title: t('floor.fields.assigned'),
      key: 'assigned',
      render: (_, ticket) =>
        ticket.assignedUsers.length > 0
          ? ticket.assignedUsers.map((u) => u.name).join(', ')
          : t('orders.sample.unassigned'),
    },
    {
      title: t('orders.sample.notes'),
      key: 'notes',
      render: (_, ticket) => ticket.notes ?? ticket.pauseReason ?? '—',
    },
  ];

  return (
    <Card title={t('orders.sample.title')}>
      <Space direction="vertical" size={16} style={{ width: '100%' }}>
        <Descriptions column={{ xs: 1, md: 2 }} size="small">
          <Descriptions.Item label={t('orders.sample.revisions')}>
            <Typography.Text strong data-testid="sample-revisions">
              {order.sampleRevisions}
            </Typography.Text>
          </Descriptions.Item>
          <Descriptions.Item label={t('orders.sample.sampleRequired')}>
            <Space size={8} wrap>
              <Switch
                checked={order.sampleRequired}
                disabled={!canToggleSampleRequired}
                loading={toggling}
                onChange={(checked) => void handleToggleSampleRequired(checked)}
              />
              {!canToggleSampleRequired && (
                <Typography.Text type="secondary">
                  {t('orders.sample.sampleRequiredLocked')}
                </Typography.Text>
              )}
            </Space>
          </Descriptions.Item>
        </Descriptions>

        <div>
          <Typography.Text strong style={{ display: 'block', marginBottom: 8 }}>
            {t('orders.sample.tickets')}
          </Typography.Text>
          {tickets.length === 0 ? (
            <Empty description={t('orders.sample.noTickets')} image={Empty.PRESENTED_IMAGE_SIMPLE} />
          ) : wide ? (
            <div className="responsive-table">
              <Table<TicketSummaryDto>
                columns={columns}
                dataSource={tickets}
                rowKey={(ticket) => ticket.id}
                pagination={false}
                size="small"
              />
            </div>
          ) : (
            <Space direction="vertical" size={8} style={{ width: '100%' }}>
              {tickets.map((ticket) => (
                <Card key={ticket.id} size="small" style={{ width: '100%' }}>
                  <Space direction="vertical" size={4} style={{ width: '100%' }}>
                    <Space wrap size={6}>
                      <Typography.Text strong>
                        {linesById.get(ticket.orderLineId)?.description ?? ticket.orderLineId}
                      </Typography.Text>
                      <Tag color="blue">{t('orders.sample.floor', { floor: ticket.floor })}</Tag>
                      <Tag color={ticketStatusColor(ticket.status)}>
                        {t('floor.status.' + ticket.status)}
                      </Tag>
                      {ticket.revision > 0 && (
                        <Tag color="purple">
                          {t('orders.sample.revision', { revision: ticket.revision })}
                        </Tag>
                      )}
                    </Space>
                    <Typography.Text type="secondary">
                      {ticket.assignedUsers.length > 0
                        ? ticket.assignedUsers.map((u) => u.name).join(', ')
                        : t('orders.sample.unassigned')}
                    </Typography.Text>
                    {ticket.notes && <Alert type="info" message={ticket.notes} />}
                    {ticket.pauseReason && <Alert type="warning" message={ticket.pauseReason} />}
                  </Space>
                </Card>
              ))}
            </Space>
          )}
        </div>

        <div data-testid="sample-photos">
          <Typography.Text strong style={{ display: 'block', marginBottom: 8 }}>
            {t('orders.sample.photos')}
          </Typography.Text>
          {allPhotos.length === 0 ? (
            <Typography.Text type="secondary">{t('orders.sample.noPhotos')}</Typography.Text>
          ) : (
            <Space wrap size={8}>
              {allPhotos.map((photo) => (
                <SamplePhotoThumb key={photo.id} file={photo} />
              ))}
            </Space>
          )}
        </div>
      </Space>
    </Card>
  );
}
