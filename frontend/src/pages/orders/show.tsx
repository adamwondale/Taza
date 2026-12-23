import { ArrowLeftOutlined, CopyOutlined, DownloadOutlined, EditOutlined, FilePdfOutlined, LinkOutlined, UserAddOutlined } from '@ant-design/icons';
import { useInvalidate, useOne } from '@refinedev/core';
import { useQuery } from '@tanstack/react-query';
import {
  Alert,
  App as AntApp,
  Button,
  Card,
  Descriptions,
  List,
  Modal,
  Progress,
  Select,
  Space,
  Spin,
  Steps,
  Table,
  Tabs,
  Tag,
  Timeline,
  Typography,
} from 'antd';
import type { TableProps } from 'antd';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useParams } from 'react-router';
import type { ApprovalLog, OrderDetail, OrderLine, OrderStatus, OrderStatusHistory } from '../../api/contracts';
import { downloadFile } from '../../api/files';
import { downloadDeliveryNotePdf, downloadQuotationPdf, duplicateOrder, linkOrder, listOrders, selfAssignOrder } from '../../api/orders';
import { useSession } from '../../api/session';
import { AllowedActions } from '../../components/AllowedActions';
import { DualDate } from '../../components/DualDate';
import { Money } from '../../components/Money';
import { OrderBillingTab } from '../../components/OrderBillingTab';
import { OrderMaterialsTab } from '../../components/OrderMaterialsTab';
import { OrderSamplesPanel } from '../../components/OrderSamplesPanel';
import { ProofGallery } from '../../components/ProofGallery';
import { StatusBadge } from '../../components/StatusBadge';
import { useMediaQuery } from '../../components/useMediaQuery';

type TimelineEntry =
  | { kind: 'history'; id: string; at: string; item: OrderStatusHistory }
  | { kind: 'approval'; id: string; at: string; item: ApprovalLog };

function getOrderStep(status: OrderStatus): { current: number; stepStatus: 'process' | 'finish' | 'error' | 'wait' } {
  switch (status) {
    case 'pendingReview':
      return { current: 0, stepStatus: 'process' };
    case 'designInProgress':
    case 'proofUploaded':
    case 'awaitingDesignApproval':
    case 'designApproved':
      return { current: 1, stepStatus: 'process' };
    case 'sampleInProduction':
    case 'sampleReady':
    case 'awaitingSampleApproval':
    case 'sampleApproved':
      return { current: 2, stepStatus: 'process' };
    case 'massProductionActive':
    case 'productionCompleted':
      return { current: 3, stepStatus: 'process' };
    case 'readyForDelivery':
      return { current: 5, stepStatus: 'process' };
    case 'deliveredAndClosed':
      return { current: 5, stepStatus: 'finish' };
    case 'onHold':
      return { current: 0, stepStatus: 'wait' };
    case 'cancelled':
      return { current: 0, stepStatus: 'error' };
  }
}

export function OrderShowPage() {
  const { id } = useParams();
  const { t, i18n } = useTranslation();
  const { message } = AntApp.useApp();
  const navigate = useNavigate();
  const invalidate = useInvalidate();
  const { user } = useSession();
  const desktop = useMediaQuery('(min-width: 768px)');
  const canCreate = user?.permissions.includes('orders.create') ?? false;
  const [duplicating, setDuplicating] = useState(false);
  const [selfAssigning, setSelfAssigning] = useState(false);
  const [downloadingQuotation, setDownloadingQuotation] = useState(false);
  const [downloadingDeliveryId, setDownloadingDeliveryId] = useState<string | null>(null);
  const [linkModalOpen, setLinkModalOpen] = useState(false);
  const [linkSearch, setLinkSearch] = useState('');
  const [selectedLinkedOrderId, setSelectedLinkedOrderId] = useState<string | undefined>(undefined);
  const [linking, setLinking] = useState(false);

  const linkCandidates = useQuery({
    queryKey: ['orders', 'link-candidates', linkSearch],
    queryFn: () => listOrders(new URLSearchParams({ pageSize: '20', ...(linkSearch.trim() ? { q: linkSearch.trim() } : {}) })),
    enabled: linkModalOpen && canCreate,
  });

  const { query, result: order } = useOne<OrderDetail>({
    resource: 'orders',
    id: id ?? '',
    queryOptions: { enabled: !!id, retry: false, gcTime: 0 },
  });

  const timelineEntries = useMemo<TimelineEntry[]>(() => {
    if (!order) {
      return [];
    }
    const entries: TimelineEntry[] = [
      ...order.history.map((item) => ({ kind: 'history' as const, id: `h-${item.id}`, at: item.at, item })),
      ...(order.approvalLogs ?? []).map((item) => ({ kind: 'approval' as const, id: `a-${item.id}`, at: item.at, item })),
    ];
    return entries.sort((a, b) => a.at.localeCompare(b.at));
  }, [order]);

  if (query.isLoading) {
    return <Spin aria-label={t('common.loading')} />;
  }

  if (query.error || !order) {
    return <Alert showIcon type="error" message={query.error?.message ?? t('errors.NOT_FOUND')} />;
  }

  const showPrices = order.totalAmount !== undefined;
  const canViewBilling = user?.permissions.includes('prices.view') ?? false;
  const { current, stepStatus } = getOrderStep(order.status);
  const showSelfAssign = order.status === 'designInProgress'
    && !order.assignedDesignerId
    && user?.role === 'designer';
  const showDesignSection = order.status !== 'pendingReview'
    || (order.proofs?.length ?? 0) > 0
    || order.assignedDesignerId !== null
    || order.designRevisions > 0;
  const showSampleSection = true;
  const isReadOnlyOrder = order.status === 'deliveredAndClosed' || order.status === 'cancelled';
  const showDeliveryProgress = order.status === 'readyForDelivery'
    || order.status === 'deliveredAndClosed'
    || (order.deliveries?.length ?? 0) > 0;
  const productionLines = order.lines.filter((line) => line.kind === 'print' || line.kind === 'garment');

  async function handleDuplicate() {
    if (!order) {
      return;
    }
    setDuplicating(true);
    try {
      const created = await duplicateOrder(order.id);
      void message.success(t('orders.duplicated'));
      await invalidate({ resource: 'orders', invalidates: ['list'] });
      void navigate('/orders/' + created.id);
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setDuplicating(false);
    }
  }

  async function handleSelfAssign() {
    if (!order) {
      return;
    }
    setSelfAssigning(true);
    try {
      await selfAssignOrder(order.id, order.rowVersion);
      void message.success(t('designQueue.selfAssigned'));
      await invalidate({ resource: 'orders', invalidates: ['list', 'detail'], id: order.id });
      await query.refetch();
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setSelfAssigning(false);
    }
  }

  async function handleQuotationPdf() {
    if (!order) {
      return;
    }
    setDownloadingQuotation(true);
    try {
      await downloadQuotationPdf(order.id, i18n.resolvedLanguage ?? 'am');
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setDownloadingQuotation(false);
    }
  }

  async function handleDeliveryNotePdf(deliveryId: string) {
    if (!order) {
      return;
    }
    setDownloadingDeliveryId(deliveryId);
    try {
      await downloadDeliveryNotePdf(order.id, deliveryId, i18n.resolvedLanguage ?? 'am');
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setDownloadingDeliveryId(null);
    }
  }

  async function handleLinkOrder() {
    if (!order || !selectedLinkedOrderId) {
      void message.error(t('linkedOrders.required'));
      return;
    }
    setLinking(true);
    try {
      await linkOrder(order.id, selectedLinkedOrderId);
      void message.success(t('linkedOrders.success'));
      setLinkModalOpen(false);
      setSelectedLinkedOrderId(undefined);
      setLinkSearch('');
      await invalidate({ resource: 'orders', invalidates: ['detail'], id: order.id });
      await query.refetch();
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setLinking(false);
    }
  }

  const lineColumns: NonNullable<TableProps<OrderLine>['columns']> = [
    { title: '#', dataIndex: 'lineNo', key: 'lineNo', width: 56 },
    {
      title: t('orders.lines.kind'),
      key: 'kind',
      render: (_, line) => <Tag>{t('orders.lineKinds.' + line.kind)}</Tag>,
    },
    {
      title: t('orders.lines.description'),
      key: 'description',
      render: (_, line) => (
        <Space direction="vertical" size={4}>
          <Typography.Text strong>{line.description}</Typography.Text>
          {line.sizeBreakdown && Object.keys(line.sizeBreakdown).length > 0 && (
            <Space wrap size={4}>
              {Object.entries(line.sizeBreakdown).map(([size, qty]) => (
                <Tag key={size}>{`${size}: ${qty}`}</Tag>
              ))}
            </Space>
          )}
        </Space>
      ),
    },
    {
      title: t('orders.lines.quantity'),
      key: 'quantity',
      render: (_, line) => `${line.quantity} ${line.unit}`,
    },
    ...(showPrices
      ? [
          {
            title: t('orders.lines.unitPrice'),
            key: 'unitPrice',
            render: (_: unknown, line: OrderLine) => <Money value={line.unitPrice} />,
          },
          {
            title: t('orders.lines.lineTotal'),
            key: 'lineTotal',
            render: (_: unknown, line: OrderLine) => <Money value={line.lineTotal} />,
          },
        ]
      : []),
  ];

  return (
    <section className="page-stack">
      <div className="page-title users-page-heading">
        <div>
          <Link to="/orders">
            <Button type="link" icon={<ArrowLeftOutlined />} style={{ paddingInlineStart: 0 }}>
              {t('orders.backToList')}
            </Button>
          </Link>
          <Space align="center" wrap>
            <Typography.Title level={1}>
              {`${order.orderNo} — ${order.title}`}
            </Typography.Title>
            <StatusBadge status={order.status} testId="order-status-badge" />
            <Tag data-testid="order-category">{t('orders.categories.' + order.category)}</Tag>
            {order.isOverdue && (
              <Tag color="error" data-testid="order-overdue-tag">
                {t('orders.overdue')}
              </Tag>
            )}
          </Space>
        </div>
        <Space wrap>
          {canViewBilling && (
            <Button
              data-testid="order-quotation-pdf"
              size="large"
              icon={<FilePdfOutlined />}
              loading={downloadingQuotation}
              onClick={() => void handleQuotationPdf()}
            >
              {t('documents.quotationPdf')}
            </Button>
          )}
          {canCreate && order.status === 'pendingReview' && (
            <Link to={`/orders/${order.id}/edit`}>
              <Button data-testid="order-edit" size="large" icon={<EditOutlined />}>
                {t('orders.edit')}
              </Button>
            </Link>
          )}
          {canCreate && (
            <Button
              data-testid="order-duplicate"
              size="large"
              icon={<CopyOutlined />}
              loading={duplicating}
              onClick={() => void handleDuplicate()}
            >
              {t('orders.duplicate')}
            </Button>
          )}
        </Space>
      </div>

      <Tabs
        defaultActiveKey="overview"
        items={[
          {
            key: 'overview',
            label: t('orders.tabs.overview'),
            children: (
              <div className="page-stack">
      <Card>
        <Steps
          size="small"
          direction={desktop ? 'horizontal' : 'vertical'}
          current={current}
          status={stepStatus}
          items={[
            { title: t('orders.steps.intake') },
            { title: t('orders.steps.design') },
            { title: t('orders.steps.sample') },
            { title: t('orders.steps.production') },
            { title: t('orders.steps.payment') },
            { title: t('orders.steps.delivery') },
          ]}
        />
      </Card>

      {isReadOnlyOrder && (
        <Alert
          type="info"
          showIcon
          data-testid="order-readonly-banner"
          message={order.status === 'cancelled' ? t('orders.readonlyBannerCancelled') : t('orders.readonlyBanner')}
        />
      )}

      {(order.allowedActions.length > 0 || order.blockedActions.length > 0) && (
        <Card title={t('orders.actions.title')}>
          <AllowedActions order={order} onCompleted={() => { void query.refetch(); }} />
        </Card>
      )}

      {showDeliveryProgress && (
        <Card title={t('orders.delivery.title')} data-testid="delivery-progress">
          <Space direction="vertical" size={16} style={{ width: '100%' }}>
            <Space direction="vertical" size={10} style={{ width: '100%' }}>
              {productionLines.map((line) => {
                const delivered = line.deliveredQty ?? 0;
                const percent = line.quantity > 0
                  ? Math.min(100, Math.round((delivered / line.quantity) * 100))
                  : 0;
                return (
                  <div key={line.id}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 4 }}>
                      <Typography.Text strong>{`${line.lineNo}. ${line.description}`}</Typography.Text>
                      <Typography.Text>
                        {t('orders.delivery.qtyHint', {
                          delivered,
                          ordered: line.quantity,
                          unit: line.unit,
                        })}
                      </Typography.Text>
                    </div>
                    <Progress
                      percent={percent}
                      status={delivered >= line.quantity ? 'success' : 'active'}
                      showInfo={false}
                    />
                  </div>
                );
              })}
            </Space>

            <div>
              <Typography.Text strong style={{ display: 'block', marginBottom: 8 }}>
                {t('orders.delivery.historyTitle')}
              </Typography.Text>
              {(order.deliveries?.length ?? 0) === 0 ? (
                <Typography.Text type="secondary">{t('orders.delivery.noDeliveries')}</Typography.Text>
              ) : (
                <Space direction="vertical" size={8} style={{ width: '100%' }}>
                  {(order.deliveries ?? []).map((delivery) => (
                    <Card key={delivery.id} size="small">
                      <Space direction="vertical" size={4} style={{ width: '100%' }}>
                        <Space wrap size={8} style={{ justifyContent: 'space-between', width: '100%' }}>
                          <Typography.Text strong>
                            {t('orders.delivery.receivedBy', { name: delivery.receiverName })}
                            {` (${delivery.receiverPhone})`}
                          </Typography.Text>
                          <DualDate value={delivery.deliveredAt.slice(0, 10)} showBoth={false} />
                        </Space>
                        <Space wrap size={4}>
                          {delivery.lines.map((dl) => (
                            <Tag key={dl.id}>{`${dl.description}: ${dl.quantity} ${dl.unit}`}</Tag>
                          ))}
                        </Space>
                        {delivery.notes && <Typography.Text>{delivery.notes}</Typography.Text>}
                        <Space wrap size={8}>
                          <Typography.Text type="secondary">
                            {t('orders.delivery.recordedBy', { actor: delivery.recordedByName })}
                          </Typography.Text>
                          {delivery.photo && (
                            <Button
                              size="small"
                              icon={<DownloadOutlined />}
                              onClick={() => void downloadFile(delivery.photo!.id, delivery.photo!.name)}
                            >
                              {t('orders.delivery.downloadPhoto')}
                            </Button>
                          )}
                          <Button
                            size="small"
                            data-testid="delivery-note-pdf"
                            icon={<FilePdfOutlined />}
                            loading={downloadingDeliveryId === delivery.id}
                            onClick={() => void handleDeliveryNotePdf(delivery.id)}
                          >
                            {t('documents.deliveryNotePdf')}
                          </Button>
                        </Space>
                      </Space>
                    </Card>
                  ))}
                </Space>
              )}
            </div>
          </Space>
        </Card>
      )}

      {showDesignSection && (
        <Card
          title={t('orders.design.title')}
          extra={showSelfAssign ? (
            <Button
              type="primary"
              size="large"
              icon={<UserAddOutlined />}
              data-testid="self-assign"
              loading={selfAssigning}
              onClick={() => void handleSelfAssign()}
            >
              {t('designQueue.selfAssign')}
            </Button>
          ) : undefined}
        >
          <Space direction="vertical" size={16} style={{ width: '100%' }}>
            <Descriptions column={{ xs: 1, md: 2 }} size="small">
              <Descriptions.Item label={t('orders.design.assignedDesigner')}>
                {order.assignedDesignerName ?? t('orders.design.unassigned')}
              </Descriptions.Item>
              <Descriptions.Item label={t('orders.design.revisions')}>
                <Typography.Text strong data-testid="design-revisions">
                  {order.designRevisions}
                </Typography.Text>
              </Descriptions.Item>
            </Descriptions>
            <ProofGallery proofs={order.proofs ?? []} />
          </Space>
        </Card>
      )}

      {showSampleSection && (
        <OrderSamplesPanel order={order} onOrderUpdated={() => { void query.refetch(); }} />
      )}

      <Card title={t('orders.details')}>
        <Descriptions column={{ xs: 1, md: 2 }}>
          <Descriptions.Item label={t('orders.fields.client')}>
            <Link to={`/clients/${order.clientId}`}>{order.clientName}</Link>
          </Descriptions.Item>
          <Descriptions.Item label={t('orders.fields.deadline')}>
            <DualDate value={order.deadline} />
          </Descriptions.Item>
          <Descriptions.Item label={t('orders.fields.priority')}>
            {t('orders.priorities.' + order.priority)}
          </Descriptions.Item>
          <Descriptions.Item label={t('orders.fields.sampleRequired')}>
            {t(order.sampleRequired ? 'orders.fields.yes' : 'orders.fields.no')}
          </Descriptions.Item>
          <Descriptions.Item label={t('orders.fields.materialStatus')}>
            {t('orders.materialStatuses.' + order.materialStatus)}
          </Descriptions.Item>
          <Descriptions.Item label={t('orders.fields.paymentTerms')}>
            {t('orders.paymentTerms.' + order.paymentTerms)}
          </Descriptions.Item>
          {order.paymentTerms === 'deposit' && (
            <>
              <Descriptions.Item label={t('orders.fields.depositPercent')}>
                {`${order.depositPercent}%`}
              </Descriptions.Item>
              <Descriptions.Item label={t('orders.fields.depositGate')}>
                {t('orders.depositGates.' + order.depositGate)}
              </Descriptions.Item>
            </>
          )}
          <Descriptions.Item label={t('orders.fields.paymentStatus')}>
            {t('orders.paymentStatuses.' + order.paymentStatus)}
          </Descriptions.Item>
          <Descriptions.Item label={t('orders.fields.createdAt')}>
            <DualDate value={order.createdAt.slice(0, 10)} />
          </Descriptions.Item>
          {order.specifications?.description && (
            <Descriptions.Item label={t('orders.fields.description')} span={2}>
              {order.specifications.description}
            </Descriptions.Item>
          )}
        </Descriptions>
      </Card>

      <Card title={t('orders.lines.title')}>
        {desktop ? (
          <div className="responsive-table">
            <Table<OrderLine>
              columns={lineColumns}
              dataSource={order.lines}
              rowKey={(line) => line.id}
              pagination={false}
            />
          </div>
        ) : (
          <div className="order-lines-stack">
            {order.lines.map((line) => (
              <Card key={line.id} size="small">
                <div className="user-card-content">
                  <div className="user-card-heading">
                    <Typography.Text strong>{`${line.lineNo}. ${line.description}`}</Typography.Text>
                    <Tag>{t('orders.lineKinds.' + line.kind)}</Tag>
                  </div>
                  {line.sizeBreakdown && Object.keys(line.sizeBreakdown).length > 0 && (
                    <Space wrap size={4}>
                      {Object.entries(line.sizeBreakdown).map(([size, qty]) => (
                        <Tag key={size}>{`${size}: ${qty}`}</Tag>
                      ))}
                    </Space>
                  )}
                  <dl className="user-details">
                    <dt>{t('orders.lines.quantity')}</dt>
                    <dd>{`${line.quantity} ${line.unit}`}</dd>
                    {showPrices && line.unitPrice !== undefined && (
                      <>
                        <dt>{t('orders.lines.unitPrice')}</dt>
                        <dd><Money value={line.unitPrice} /></dd>
                        <dt>{t('orders.lines.lineTotal')}</dt>
                        <dd><Money value={line.lineTotal} /></dd>
                      </>
                    )}
                  </dl>
                </div>
              </Card>
            ))}
          </div>
        )}
      </Card>

      {showPrices && (
        <Card title={t('orders.quotation')}>
          <Descriptions column={{ xs: 1, md: 3 }}>
            <Descriptions.Item label={t('orders.fields.subtotal')}>
              <Money value={order.subtotal} />
            </Descriptions.Item>
            <Descriptions.Item label={t('orders.fields.discount')}>
              <Money value={order.discount} />
            </Descriptions.Item>
            <Descriptions.Item label={t('orders.fields.totalAmount')}>
              <Typography.Text strong data-testid="order-total">
                <Money value={order.totalAmount} />
              </Typography.Text>
            </Descriptions.Item>
          </Descriptions>
        </Card>
      )}

      <Card
        title={t('linkedOrders.title')}
        data-testid="linked-orders"
        extra={canCreate ? (
          <Button
            data-testid="link-order"
            size="large"
            icon={<LinkOutlined />}
            onClick={() => setLinkModalOpen(true)}
          >
            {t('linkedOrders.add')}
          </Button>
        ) : undefined}
      >
        {(order.linkedOrders?.length ?? 0) === 0 ? (
          <Typography.Text type="secondary">{t('linkedOrders.empty')}</Typography.Text>
        ) : (
          <List
            dataSource={order.linkedOrders ?? []}
            renderItem={(linked) => (
              <List.Item>
                <Space wrap size={8}>
                  <Link to={`/orders/${linked.id}`}>
                    {`${linked.orderNo} — ${linked.title}`}
                  </Link>
                  <Tag>{t('orders.categories.' + linked.category, { defaultValue: linked.category })}</Tag>
                  <StatusBadge status={linked.status} />
                </Space>
              </List.Item>
            )}
          />
        )}
      </Card>

      <Card title={t('orders.timeline.title')}>
        <div data-testid="order-timeline">
          <Timeline
            items={timelineEntries.map((entry) => {
              if (entry.kind === 'history') {
                const h = entry.item;
                return {
                  key: entry.id,
                  children: (
                    <Space direction="vertical" size={2}>
                      <Space wrap size={6}>
                        <StatusBadge status={h.toStatus} />
                        <Typography.Text strong>
                          {t('orders.actions.' + h.action, { defaultValue: h.action })}
                        </Typography.Text>
                        <Typography.Text type="secondary">
                          {t('orders.timeline.by', { actor: h.actorName })}
                        </Typography.Text>
                      </Space>
                      {h.note && <Typography.Text>{h.note}</Typography.Text>}
                      <DualDate value={h.at.slice(0, 10)} showBoth={false} />
                    </Space>
                  ),
                };
              }

              const log = entry.item;
              return {
                key: entry.id,
                children: (
                  <Space direction="vertical" size={2}>
                    <Space wrap size={6}>
                      {log.sharedChannel && (
                        <Typography.Text strong>
                          {t('orders.timeline.sharedVia', {
                            channel: t('orders.shareChannels.' + log.sharedChannel),
                          })}
                        </Typography.Text>
                      )}
                      {log.decision && (
                        <Typography.Text strong>
                          {t('orders.timeline.decisionLogged', {
                            decision: t('orders.decisions.' + log.decision),
                          })}
                        </Typography.Text>
                      )}
                      <Typography.Text type="secondary">
                        {t('orders.timeline.by', { actor: log.actorName })}
                      </Typography.Text>
                    </Space>
                    {log.clientContact && (
                      <Typography.Text>
                        {t('orders.timeline.contact', { contact: log.clientContact })}
                      </Typography.Text>
                    )}
                    {log.notes && <Typography.Text>{log.notes}</Typography.Text>}
                    {log.evidenceFile && (
                      <Button
                        size="small"
                        icon={<DownloadOutlined />}
                        onClick={() => void downloadFile(log.evidenceFile!.id, log.evidenceFile!.name)}
                      >
                        {`${t('orders.timeline.downloadEvidence')}: ${log.evidenceFile.name}`}
                      </Button>
                    )}
                    <DualDate value={log.at.slice(0, 10)} showBoth={false} />
                  </Space>
                ),
              };
            })}
          />
        </div>
      </Card>
              </div>
            ),
          },
          {
            key: 'materials',
            label: <span data-testid="tab-materials">{t('orders.tabs.materials')}</span>,
            children: (
              <OrderMaterialsTab
                orderId={order.id}
                onOrderUpdated={() => {
                  void query.refetch();
                }}
              />
            ),
          },
          ...(canViewBilling
            ? [
                {
                  key: 'billing',
                  label: <span data-testid="tab-billing">{t('orders.tabs.billing')}</span>,
                  children: (
                    <OrderBillingTab
                      orderId={order.id}
                      orderStatus={order.status}
                      onOrderUpdated={() => {
                        void query.refetch();
                      }}
                    />
                  ),
                },
              ]
            : []),
        ]}
      />
      <Modal
        title={t('linkedOrders.modalTitle')}
        open={linkModalOpen}
        onCancel={() => {
          setLinkModalOpen(false);
          setSelectedLinkedOrderId(undefined);
        }}
        onOk={() => void handleLinkOrder()}
        okText={t('linkedOrders.submit')}
        cancelText={t('linkedOrders.cancel')}
        confirmLoading={linking}
      >
        <Space direction="vertical" size={8} style={{ width: '100%' }}>
          <Typography.Text>{t('linkedOrders.selectLabel')}</Typography.Text>
          <Select
            showSearch
            filterOption={false}
            style={{ width: '100%' }}
            placeholder={t('linkedOrders.selectPlaceholder')}
            value={selectedLinkedOrderId}
            loading={linkCandidates.isFetching}
            onSearch={(val) => setLinkSearch(val)}
            onChange={(val) => setSelectedLinkedOrderId(val)}
            options={(linkCandidates.data?.items ?? [])
              .filter((candidate) => candidate.id !== order.id && !(order.linkedOrders ?? []).some((l) => l.id === candidate.id))
              .map((candidate) => ({
                value: candidate.id,
                label: `${candidate.orderNo} — ${candidate.title}`,
              }))}
          />
        </Space>
      </Modal>
    </section>
  );
}
