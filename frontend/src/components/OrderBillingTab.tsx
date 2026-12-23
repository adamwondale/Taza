import { BankOutlined, PlusOutlined, RollbackOutlined, SafetyCertificateOutlined } from '@ant-design/icons';
import {
  Alert,
  App as AntApp,
  Button,
  Card,
  Descriptions,
  Drawer,
  Empty,
  Input,
  Modal,
  Select,
  Space,
  Spin,
  Table,
  Tag,
  Typography,
} from 'antd';
import type { TableProps } from 'antd';
import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  addChequeEvent,
  authorizeCredit,
  createInvoice,
  getOrderBilling,
  recordPayment,
  recordRefundDecision,
  reversePayment,
} from '../api/billing';
import type {
  ChequeStatus,
  InvoiceDto,
  InvoiceType,
  OrderBillingDto,
  OrderStatus,
  PaymentDto,
  PaymentMethod,
  PaymentStatus,
  RefundDecisionType,
} from '../api/contracts';
import { useSession } from '../api/session';
import { DualDate } from './DualDate';
import { Money } from './Money';
import { useMediaQuery } from './useMediaQuery';

interface OrderBillingTabProps {
  orderId: string;
  orderStatus: OrderStatus;
  onOrderUpdated?: () => void;
}

function paymentStatusColor(status: PaymentStatus): string {
  switch (status) {
    case 'paid':
      return 'success';
    case 'partial':
      return 'processing';
    case 'creditAuthorized':
      return 'blue';
    case 'overdue':
    case 'refundDue':
      return 'error';
    default:
      return 'default';
  }
}

function chequeStatusColor(status: ChequeStatus): string {
  switch (status) {
    case 'cleared':
      return 'success';
    case 'deposited':
      return 'processing';
    case 'bounced':
      return 'error';
    default:
      return 'warning';
  }
}

function nextChequeStatuses(current?: ChequeStatus | null): ChequeStatus[] {
  if (current === 'received') {
    return ['deposited'];
  }
  if (current === 'deposited') {
    return ['cleared', 'bounced'];
  }
  return [];
}

function todayIso(): string {
  return new Date().toISOString().slice(0, 10);
}

function addDaysIso(days: number): string {
  const date = new Date();
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
}

interface ResponsiveFormSheetProps {
  open: boolean;
  title: string;
  isModal: boolean;
  saving: boolean;
  submitLabel: string;
  onCancel: () => void;
  onSubmit: () => void;
  children: React.ReactNode;
  testId?: string;
}

function ResponsiveFormSheet({
  open,
  title,
  isModal,
  saving,
  submitLabel,
  onCancel,
  onSubmit,
  children,
  testId,
}: ResponsiveFormSheetProps) {
  const { t } = useTranslation();

  const footer = (
    <Space style={{ width: '100%', justifyContent: 'flex-end' }} wrap>
      <Button onClick={onCancel} disabled={saving} size={isModal ? 'middle' : 'large'}>
        {t('common.cancel')}
      </Button>
      <Button
        type="primary"
        loading={saving}
        onClick={onSubmit}
        size={isModal ? 'middle' : 'large'}
      >
        {submitLabel}
      </Button>
    </Space>
  );

  if (isModal) {
    return (
      <Modal
        open={open}
        title={title}
        onCancel={onCancel}
        footer={footer}
        destroyOnHidden
        data-testid={testId}
      >
        {children}
      </Modal>
    );
  }

  return (
    <Drawer
      open={open}
      title={title}
      placement="bottom"
      height="auto"
      onClose={onCancel}
      destroyOnHidden
      data-testid={testId}
    >
      <div style={{ display: 'flex', flexDirection: 'column', gap: 16, width: '100%', paddingBottom: 8 }}>
        {children}
        <div style={{ paddingTop: 12, borderTop: '1px solid #f0f0f0' }}>
          {footer}
        </div>
      </div>
    </Drawer>
  );
}

export function OrderBillingTab({ orderId, orderStatus, onOrderUpdated }: OrderBillingTabProps) {
  const { t } = useTranslation();
  const { message } = AntApp.useApp();
  const { user } = useSession();
  const isDesktop = useMediaQuery('(min-width: 992px)');
  const isModal = useMediaQuery('(min-width: 768px)');

  const canCreateInvoice = user?.permissions.includes('invoices.create') ?? false;
  const canRecordPayment = user?.permissions.includes('payments.record') ?? false;
  const canReversePayment = user?.permissions.includes('payments.reverse') ?? false;
  const canAuthorizeCredit = user?.permissions.includes('orders.authorize-credit') ?? false;

  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [billing, setBilling] = useState<OrderBillingDto | null>(null);

  // Invoice modal/drawer state
  const [invoiceOpen, setInvoiceOpen] = useState(false);
  const [invoiceType, setInvoiceType] = useState<InvoiceType>('final');
  const [invoiceAmount, setInvoiceAmount] = useState('');
  const [invoiceVat, setInvoiceVat] = useState('0');
  const [invoiceWithholding, setInvoiceWithholding] = useState('0');
  const [invoiceFiscalNo, setInvoiceFiscalNo] = useState('');
  const [invoiceSaving, setInvoiceSaving] = useState(false);

  // Payment modal/drawer state
  const [paymentOpen, setPaymentOpen] = useState(false);
  const [paymentMethod, setPaymentMethod] = useState<PaymentMethod>('cash');
  const [paymentAmount, setPaymentAmount] = useState('');
  const [paymentReference, setPaymentReference] = useState('');
  const [paymentBankName, setPaymentBankName] = useState('');
  const [paymentChequeNo, setPaymentChequeNo] = useState('');
  const [paymentReceivedAt, setPaymentReceivedAt] = useState(todayIso);
  const [paymentSaving, setPaymentSaving] = useState(false);

  // Reverse modal/drawer state
  const [reverseTarget, setReverseTarget] = useState<PaymentDto | null>(null);
  const [reverseReason, setReverseReason] = useState('');
  const [reverseSaving, setReverseSaving] = useState(false);

  // Cheque status modal/drawer state
  const [chequeTarget, setChequeTarget] = useState<PaymentDto | null>(null);
  const [chequeNextStatus, setChequeNextStatus] = useState<ChequeStatus>('deposited');
  const [chequeBounceReason, setChequeBounceReason] = useState('');
  const [chequeBounceError, setChequeBounceError] = useState<string | null>(null);
  const [chequeSaving, setChequeSaving] = useState(false);

  // Credit modal/drawer state
  const [creditOpen, setCreditOpen] = useState(false);
  const [creditAmount, setCreditAmount] = useState('');
  const [creditDueDate, setCreditDueDate] = useState(() => addDaysIso(30));
  const [creditNote, setCreditNote] = useState('');
  const [creditSaving, setCreditSaving] = useState(false);

  // Refund decision modal/drawer state
  const [refundOpen, setRefundOpen] = useState(false);
  const [refundDecision, setRefundDecision] = useState<RefundDecisionType>('refund');
  const [refundReason, setRefundReason] = useState('');
  const [refundPaymentId, setRefundPaymentId] = useState<string | undefined>(undefined);
  const [refundSaving, setRefundSaving] = useState(false);

  const loadBilling = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const data = await getOrderBilling(orderId);
      setBilling(data);
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setLoading(false);
    }
  }, [orderId, t]);

  useEffect(() => {
    void loadBilling();
  }, [loadBilling]);

  async function refreshAfterMutation() {
    await loadBilling();
    onOrderUpdated?.();
  }

  function openInvoiceDialog() {
    const invoicedTotal = (billing?.invoices ?? []).reduce((sum, inv) => sum + inv.amount, 0);
    const remaining = Math.max(0, (billing?.orderTotal ?? 0) - invoicedTotal);
    setInvoiceType(orderStatus === 'productionCompleted' || orderStatus === 'readyForDelivery' ? 'final' : 'deposit');
    setInvoiceAmount(remaining > 0 ? String(remaining) : '');
    setInvoiceVat('0');
    setInvoiceWithholding('0');
    setInvoiceFiscalNo('');
    setInvoiceOpen(true);
  }

  async function handleSubmitInvoice() {
    const amount = Number(invoiceAmount);
    if (!Number.isFinite(amount) || amount <= 0) {
      void message.error(t('billing.validation.amountPositive'));
      return;
    }
    if (!invoiceFiscalNo.trim()) {
      void message.error(t('billing.validation.fiscalReceiptRequired'));
      return;
    }
    setInvoiceSaving(true);
    try {
      await createInvoice(orderId, {
        type: invoiceType,
        amount,
        vatAmount: Number(invoiceVat) || 0,
        withholdingAmount: Number(invoiceWithholding) || 0,
        fiscalReceiptNo: invoiceFiscalNo.trim(),
      });
      setInvoiceOpen(false);
      void message.success(t('billing.invoiceCreated'));
      await refreshAfterMutation();
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setInvoiceSaving(false);
    }
  }

  function openPaymentDialog() {
    setPaymentMethod('cash');
    setPaymentAmount(billing && billing.collectable > 0 ? String(billing.collectable) : '');
    setPaymentReference('');
    setPaymentBankName('');
    setPaymentChequeNo('');
    setPaymentReceivedAt(todayIso());
    setPaymentOpen(true);
  }

  async function handleSubmitPayment() {
    const amount = Number(paymentAmount);
    if (!Number.isFinite(amount) || amount <= 0) {
      void message.error(t('billing.validation.amountPositive'));
      return;
    }
    if (!paymentReference.trim()) {
      void message.error(t('billing.validation.referenceRequired'));
      return;
    }
    setPaymentSaving(true);
    try {
      await recordPayment(orderId, {
        amount,
        method: paymentMethod,
        reference: paymentReference.trim(),
        bankName: paymentBankName.trim() || null,
        chequeNo: paymentMethod === 'cheque' ? (paymentChequeNo.trim() || paymentReference.trim()) : null,
        receivedAt: paymentReceivedAt ? new Date(`${paymentReceivedAt}T09:00:00Z`).toISOString() : null,
      });
      setPaymentOpen(false);
      void message.success(t('billing.paymentRecorded'));
      await refreshAfterMutation();
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setPaymentSaving(false);
    }
  }

  function openReverseDialog(payment: PaymentDto) {
    setReverseTarget(payment);
    setReverseReason('');
  }

  async function handleSubmitReverse() {
    if (!reverseTarget) {
      return;
    }
    if (!reverseReason.trim()) {
      void message.error(t('billing.validation.reasonRequired'));
      return;
    }
    setReverseSaving(true);
    try {
      await reversePayment(reverseTarget.id, { reason: reverseReason.trim() });
      setReverseTarget(null);
      setReverseReason('');
      void message.success(t('billing.paymentReversed'));
      await refreshAfterMutation();
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setReverseSaving(false);
    }
  }

  function openChequeDialog(payment: PaymentDto) {
    const options = nextChequeStatuses(payment.currentChequeStatus);
    if (options.length === 0) {
      return;
    }
    setChequeTarget(payment);
    setChequeNextStatus(options[0]);
    setChequeBounceReason('');
    setChequeBounceError(null);
  }

  async function handleSubmitChequeEvent() {
    if (!chequeTarget) {
      return;
    }
    if (chequeNextStatus === 'bounced' && !chequeBounceReason.trim()) {
      setChequeBounceError(t('billing.validation.reasonRequired'));
      return;
    }
    setChequeBounceError(null);
    setChequeSaving(true);
    try {
      await addChequeEvent(chequeTarget.id, {
        status: chequeNextStatus,
        reason: chequeNextStatus === 'bounced' ? chequeBounceReason.trim() : null,
      });
      setChequeTarget(null);
      setChequeBounceReason('');
      void message.success(t('billing.chequeStatusUpdated'));
      await refreshAfterMutation();
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setChequeSaving(false);
    }
  }

  function openCreditDialog() {
    setCreditAmount(billing && billing.balance > 0 ? String(billing.balance) : '');
    setCreditDueDate(addDaysIso(30));
    setCreditNote('');
    setCreditOpen(true);
  }

  async function handleSubmitCredit() {
    const amount = Number(creditAmount);
    if (!Number.isFinite(amount) || amount <= 0) {
      void message.error(t('billing.validation.amountPositive'));
      return;
    }
    if (!creditDueDate.trim()) {
      void message.error(t('billing.validation.dueDateRequired'));
      return;
    }
    setCreditSaving(true);
    try {
      await authorizeCredit(orderId, {
        amount,
        dueDate: creditDueDate.trim(),
        note: creditNote.trim() || null,
      });
      setCreditOpen(false);
      void message.success(t('billing.creditAuthorized'));
      await refreshAfterMutation();
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setCreditSaving(false);
    }
  }

  function openRefundDialog() {
    setRefundDecision('refund');
    setRefundReason('');
    setRefundPaymentId(undefined);
    setRefundOpen(true);
  }

  async function handleSubmitRefundDecision() {
    if (!refundReason.trim()) {
      void message.error(t('billing.validation.reasonRequired'));
      return;
    }
    setRefundSaving(true);
    try {
      await recordRefundDecision(orderId, {
        decision: refundDecision,
        reason: refundReason.trim(),
        refundPaymentId: refundPaymentId ?? null,
      });
      setRefundOpen(false);
      void message.success(t('billing.refundDecisionSaved'));
      await refreshAfterMutation();
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setRefundSaving(false);
    }
  }

  if (loading) {
    return <Spin aria-label={t('common.loading')} />;
  }

  if (error || !billing) {
    return <Alert showIcon type="error" message={error ?? t('errors.UNKNOWN')} />;
  }

  const invoiceColumns: NonNullable<TableProps<InvoiceDto>['columns']> = [
    {
      title: t('billing.invoiceType'),
      key: 'type',
      render: (_, inv) => <Tag>{t('billing.invoiceTypes.' + inv.type)}</Tag>,
    },
    {
      title: t('billing.fiscalReceiptNo'),
      dataIndex: 'fiscalReceiptNo',
      key: 'fiscalReceiptNo',
    },
    {
      title: t('billing.amount'),
      key: 'amount',
      render: (_, inv) => <Money value={inv.amount} />,
    },
    {
      title: t('billing.vatAmount'),
      key: 'vatAmount',
      render: (_, inv) => <Money value={inv.vatAmount} />,
    },
    {
      title: t('billing.createdBy'),
      dataIndex: 'createdByName',
      key: 'createdByName',
    },
    {
      title: t('billing.createdAt'),
      key: 'createdAt',
      render: (_, inv) => <DualDate value={inv.createdAt.slice(0, 10)} showBoth={false} />,
    },
  ];

  const isReversedPayment = (paymentId: string) =>
    billing.payments.some((p) => p.reversalOfPaymentId === paymentId);

  const paymentColumns: NonNullable<TableProps<PaymentDto>['columns']> = [
    {
      title: t('billing.method'),
      key: 'method',
      render: (_, p) => (
        <Space wrap size={4}>
          <Tag>{t('billing.methods.' + p.method)}</Tag>
          {p.reversalOfPaymentId && <Tag color="volcano">{t('billing.reversal')}</Tag>}
          {p.currentChequeStatus && (
            <Tag color={chequeStatusColor(p.currentChequeStatus)}>
              {t('billing.chequeStatuses.' + p.currentChequeStatus)}
            </Tag>
          )}
        </Space>
      ),
    },
    {
      title: t('billing.reference'),
      key: 'reference',
      render: (_, p) => (
        <Space direction="vertical" size={2}>
          <Typography.Text>{p.reference}</Typography.Text>
          {p.reason && <Typography.Text type="secondary">{p.reason}</Typography.Text>}
        </Space>
      ),
    },
    {
      title: t('billing.amount'),
      key: 'amount',
      render: (_, p) => <Money value={p.amount} />,
    },
    {
      title: t('billing.receivedAt'),
      key: 'receivedAt',
      render: (_, p) => <DualDate value={p.receivedAt.slice(0, 10)} showBoth={false} />,
    },
    {
      title: t('billing.createdBy'),
      dataIndex: 'recordedByName',
      key: 'recordedByName',
    },
    {
      title: t('users.actions'),
      key: 'actions',
      render: (_, p) => {
        const nextOptions = nextChequeStatuses(p.currentChequeStatus);
        const canReverse = canReversePayment && !p.reversalOfPaymentId && p.amount > 0 && !isReversedPayment(p.id);
        return (
          <Space wrap size={6}>
            {canRecordPayment && p.method === 'cheque' && nextOptions.length > 0 && (
              <Button
                size="small"
                icon={<BankOutlined />}
                data-testid="cheque-status"
                onClick={() => openChequeDialog(p)}
              >
                {t('billing.updateChequeStatus')}
              </Button>
            )}
            {canReverse && (
              <Button
                size="small"
                danger
                icon={<RollbackOutlined />}
                data-testid="payment-reverse"
                onClick={() => openReverseDialog(p)}
              >
                {t('billing.reversePayment')}
              </Button>
            )}
          </Space>
        );
      },
    },
  ];

  const chequePayments = billing.payments.filter((p) => p.method === 'cheque' && p.chequeEvents.length > 0);
  const showRefundButton =
    canRecordPayment &&
    (orderStatus === 'cancelled' || billing.paymentStatus === 'refundDue') &&
    !billing.refundDecision &&
    billing.paid > 0;

  const actionButtons = (
    <Space wrap size={8}>
      {canCreateInvoice && (
        <Button
          icon={<PlusOutlined />}
          data-testid="invoice-create"
          size={isDesktop ? 'middle' : 'large'}
          onClick={openInvoiceDialog}
        >
          {t('billing.createInvoice')}
        </Button>
      )}
      {canRecordPayment && (
        <Button
          type="primary"
          icon={<PlusOutlined />}
          data-testid="payment-create"
          size={isDesktop ? 'middle' : 'large'}
          onClick={openPaymentDialog}
        >
          {t('billing.recordPayment')}
        </Button>
      )}
      {canAuthorizeCredit && !billing.credit && billing.balance > 0 && orderStatus !== 'cancelled' && (
        <Button
          icon={<SafetyCertificateOutlined />}
          data-testid="action-authorize-credit"
          size={isDesktop ? 'middle' : 'large'}
          onClick={openCreditDialog}
        >
          {t('billing.authorizeCredit')}
        </Button>
      )}
      {showRefundButton && (
        <Button
          danger
          data-testid="refund-decision"
          size={isDesktop ? 'middle' : 'large'}
          onClick={openRefundDialog}
        >
          {t('billing.refundDecision')}
        </Button>
      )}
    </Space>
  );

  return (
    <div className="page-stack">
      <Card
        title={
          <Space wrap size={8}>
            <span>{t('billing.summary')}</span>
            <Tag color={paymentStatusColor(billing.paymentStatus)} data-testid="payment-status-badge">
              {t('orders.paymentStatuses.' + billing.paymentStatus)}
            </Tag>
          </Space>
        }
        extra={isDesktop ? actionButtons : undefined}
      >
        {!isDesktop && (
          <div style={{ marginBottom: 12 }}>
            {actionButtons}
          </div>
        )}
        <Descriptions column={{ xs: 1, sm: 2, md: 3 }} size="small">
          <Descriptions.Item label={t('billing.orderTotal')}>
            <Money value={billing.orderTotal} />
          </Descriptions.Item>
          <Descriptions.Item label={t('billing.paid')}>
            <Money value={billing.paid} />
          </Descriptions.Item>
          <Descriptions.Item label={t('billing.pendingCheques')}>
            <Typography.Text data-testid="order-pending-cheques">
              <Money value={billing.pending} />
            </Typography.Text>
          </Descriptions.Item>
          <Descriptions.Item label={t('billing.balance')}>
            <Typography.Text strong data-testid="order-balance">
              <Money value={billing.balance} />
            </Typography.Text>
          </Descriptions.Item>
          <Descriptions.Item label={t('billing.collectable')}>
            <Money value={billing.collectable} />
          </Descriptions.Item>
        </Descriptions>

        {billing.credit && (
          <Alert
            style={{ marginTop: 12 }}
            type={billing.paymentStatus === 'overdue' ? 'error' : 'info'}
            showIcon
            message={t('billing.credit')}
            description={
              <Space direction="vertical" size={2}>
                <Space wrap size={6}>
                  <Money value={billing.credit.amount} />
                  <span>·</span>
                  <DualDate value={billing.credit.dueDate} />
                </Space>
                <Typography.Text type="secondary">
                  {`${t('billing.authorizedBy')}: ${billing.credit.authorizedByName}`}
                </Typography.Text>
                {billing.credit.note && <Typography.Text>{billing.credit.note}</Typography.Text>}
              </Space>
            }
          />
        )}

        {billing.refundDecision && (
          <Alert
            style={{ marginTop: 12 }}
            type="success"
            showIcon
            message={t('billing.refundDecision')}
            description={
              <Space direction="vertical" size={2}>
                <Tag>{t('billing.refundDecisions.' + billing.refundDecision.decision)}</Tag>
                <Typography.Text>{billing.refundDecision.reason}</Typography.Text>
                <Typography.Text type="secondary">
                  {`${t('billing.decidedBy')}: ${billing.refundDecision.decidedByName}`}
                </Typography.Text>
              </Space>
            }
          />
        )}
      </Card>

      <Card title={t('billing.invoices')}>
        {billing.invoices.length === 0 ? (
          <Empty description={t('billing.noInvoices')} />
        ) : isDesktop ? (
          <div className="responsive-table">
            <Table<InvoiceDto>
              columns={invoiceColumns}
              dataSource={billing.invoices}
              rowKey={(inv) => inv.id}
              pagination={false}
            />
          </div>
        ) : (
          <Space direction="vertical" size={8} style={{ width: '100%' }}>
            {billing.invoices.map((inv) => (
              <Card key={inv.id} size="small">
                <Space direction="vertical" size={4} style={{ width: '100%' }}>
                  <Space wrap style={{ width: '100%', justifyContent: 'space-between' }}>
                    <Tag>{t('billing.invoiceTypes.' + inv.type)}</Tag>
                    <Typography.Text strong><Money value={inv.amount} /></Typography.Text>
                  </Space>
                  <Typography.Text>{`${t('billing.fiscalReceiptNo')}: ${inv.fiscalReceiptNo}`}</Typography.Text>
                  <DualDate value={inv.createdAt.slice(0, 10)} showBoth={false} />
                </Space>
              </Card>
            ))}
          </Space>
        )}
      </Card>

      <Card title={t('billing.payments')}>
        {billing.payments.length === 0 ? (
          <Empty description={t('billing.noPayments')} />
        ) : isDesktop ? (
          <div className="responsive-table">
            <Table<PaymentDto>
              columns={paymentColumns}
              dataSource={billing.payments}
              rowKey={(p) => p.id}
              pagination={false}
            />
          </div>
        ) : (
          <Space direction="vertical" size={10} style={{ width: '100%' }}>
            {billing.payments.map((p) => {
              const nextOptions = nextChequeStatuses(p.currentChequeStatus);
              const canReverse = canReversePayment && !p.reversalOfPaymentId && p.amount > 0 && !isReversedPayment(p.id);
              return (
                <Card key={p.id} size="small">
                  <Space direction="vertical" size={6} style={{ width: '100%' }}>
                    <Space wrap style={{ width: '100%', justifyContent: 'space-between' }}>
                      <Space wrap size={4}>
                        <Tag>{t('billing.methods.' + p.method)}</Tag>
                        {p.reversalOfPaymentId && <Tag color="volcano">{t('billing.reversal')}</Tag>}
                        {p.currentChequeStatus && (
                          <Tag color={chequeStatusColor(p.currentChequeStatus)}>
                            {t('billing.chequeStatuses.' + p.currentChequeStatus)}
                          </Tag>
                        )}
                      </Space>
                      <Typography.Text strong><Money value={p.amount} /></Typography.Text>
                    </Space>
                    <Typography.Text>{`${t('billing.reference')}: ${p.reference}`}</Typography.Text>
                    {p.reason && <Typography.Text type="secondary">{p.reason}</Typography.Text>}
                    <DualDate value={p.receivedAt.slice(0, 10)} showBoth={false} />
                    <Space wrap size={8}>
                      {canRecordPayment && p.method === 'cheque' && nextOptions.length > 0 && (
                        <Button
                          size="large"
                          icon={<BankOutlined />}
                          data-testid="cheque-status"
                          onClick={() => openChequeDialog(p)}
                        >
                          {t('billing.updateChequeStatus')}
                        </Button>
                      )}
                      {canReverse && (
                        <Button
                          size="large"
                          danger
                          icon={<RollbackOutlined />}
                          data-testid="payment-reverse"
                          onClick={() => openReverseDialog(p)}
                        >
                          {t('billing.reversePayment')}
                        </Button>
                      )}
                    </Space>
                  </Space>
                </Card>
              );
            })}
          </Space>
        )}
      </Card>

      {chequePayments.length > 0 && (
        <Card title={t('billing.chequeHistory')} data-testid="cheque-history">
          <Space direction="vertical" size={12} style={{ width: '100%' }}>
            {chequePayments.map((payment) => (
              <Card key={payment.id} size="small" title={payment.chequeNo ?? payment.reference}>
                <Space direction="vertical" size={6} style={{ width: '100%' }}>
                  {payment.chequeEvents.map((ev) => (
                    <Space key={ev.id} wrap size={8}>
                      <Tag color={chequeStatusColor(ev.status)}>
                        {t('billing.chequeStatuses.' + ev.status)}
                      </Tag>
                      <Typography.Text type="secondary">{ev.recordedByName}</Typography.Text>
                      <DualDate value={ev.recordedAt.slice(0, 10)} showBoth={false} />
                      {ev.reason && <Typography.Text>{ev.reason}</Typography.Text>}
                    </Space>
                  ))}
                </Space>
              </Card>
            ))}
          </Space>
        </Card>
      )}

      {/* Invoice Form */}
      <ResponsiveFormSheet
        open={invoiceOpen}
        title={t('billing.createInvoice')}
        isModal={isModal}
        saving={invoiceSaving}
        submitLabel={t('billing.createInvoice')}
        onCancel={() => setInvoiceOpen(false)}
        onSubmit={() => void handleSubmitInvoice()}
      >
        <Space direction="vertical" size={12} style={{ width: '100%' }}>
          <div>
            <Typography.Text>{t('billing.invoiceType')}</Typography.Text>
            <Select<InvoiceType>
              virtual={false}
              value={invoiceType}
              onChange={(val) => setInvoiceType(val)}
              style={{ width: '100%' }}
              options={[
                { value: 'deposit', label: t('billing.invoiceTypes.deposit') },
                { value: 'final', label: t('billing.invoiceTypes.final') },
              ]}
            />
          </div>
          <div>
            <Typography.Text>{t('billing.amount')}</Typography.Text>
            <Input
              inputMode="decimal"
              value={invoiceAmount}
              onChange={(e) => setInvoiceAmount(e.target.value)}
            />
          </div>
          <div>
            <Typography.Text>{t('billing.vatAmount')}</Typography.Text>
            <Input
              inputMode="decimal"
              value={invoiceVat}
              onChange={(e) => setInvoiceVat(e.target.value)}
            />
          </div>
          <div>
            <Typography.Text>{t('billing.withholdingAmount')}</Typography.Text>
            <Input
              inputMode="decimal"
              value={invoiceWithholding}
              onChange={(e) => setInvoiceWithholding(e.target.value)}
            />
          </div>
          <div>
            <Typography.Text>{t('billing.fiscalReceiptNo')}</Typography.Text>
            <Input
              value={invoiceFiscalNo}
              onChange={(e) => setInvoiceFiscalNo(e.target.value)}
            />
          </div>
        </Space>
      </ResponsiveFormSheet>

      {/* Record Payment Form */}
      <ResponsiveFormSheet
        open={paymentOpen}
        title={t('billing.recordPayment')}
        isModal={isModal}
        saving={paymentSaving}
        submitLabel={t('billing.recordPayment')}
        onCancel={() => setPaymentOpen(false)}
        onSubmit={() => void handleSubmitPayment()}
      >
        <Space direction="vertical" size={12} style={{ width: '100%' }}>
          <div>
            <Typography.Text>{t('billing.method')}</Typography.Text>
            <Select<PaymentMethod>
              virtual={false}
              data-testid="payment-method"
              value={paymentMethod}
              onChange={(val) => setPaymentMethod(val)}
              style={{ width: '100%' }}
              options={[
                { value: 'cash', label: t('billing.methods.cash') },
                { value: 'bankTransfer', label: t('billing.methods.bankTransfer') },
                { value: 'cheque', label: t('billing.methods.cheque') },
              ]}
            />
          </div>
          <div>
            <Typography.Text>{t('billing.amount')}</Typography.Text>
            <Input
              inputMode="decimal"
              data-testid="payment-amount"
              value={paymentAmount}
              onChange={(e) => setPaymentAmount(e.target.value)}
            />
          </div>
          <div>
            <Typography.Text>{t('billing.reference')}</Typography.Text>
            <Input
              data-testid="payment-reference"
              value={paymentReference}
              onChange={(e) => setPaymentReference(e.target.value)}
            />
          </div>
          {paymentMethod !== 'cash' && (
            <div>
              <Typography.Text>{t('billing.bankName')}</Typography.Text>
              <Input
                value={paymentBankName}
                onChange={(e) => setPaymentBankName(e.target.value)}
              />
            </div>
          )}
          {paymentMethod === 'cheque' && (
            <div>
              <Typography.Text>{t('billing.chequeNo')}</Typography.Text>
              <Input
                value={paymentChequeNo}
                onChange={(e) => setPaymentChequeNo(e.target.value)}
              />
            </div>
          )}
          <div>
            <Typography.Text>{t('billing.receivedAt')}</Typography.Text>
            <Input
              type="date"
              value={paymentReceivedAt}
              onChange={(e) => setPaymentReceivedAt(e.target.value)}
            />
          </div>
        </Space>
      </ResponsiveFormSheet>

      {/* Reverse Payment Form */}
      <ResponsiveFormSheet
        open={reverseTarget !== null}
        title={t('billing.reversePayment')}
        isModal={isModal}
        saving={reverseSaving}
        submitLabel={t('billing.reversePayment')}
        onCancel={() => setReverseTarget(null)}
        onSubmit={() => void handleSubmitReverse()}
      >
        <Space direction="vertical" size={12} style={{ width: '100%' }}>
          {reverseTarget && (
            <Typography.Text>
              {`${reverseTarget.reference} — `}
              <Money value={reverseTarget.amount} />
            </Typography.Text>
          )}
          <div>
            <Typography.Text>{t('billing.reverseReason')}</Typography.Text>
            <Input.TextArea
              rows={3}
              value={reverseReason}
              placeholder={t('billing.reverseReasonPlaceholder')}
              onChange={(e) => setReverseReason(e.target.value)}
            />
          </div>
        </Space>
      </ResponsiveFormSheet>

      {/* Cheque Status Update Form */}
      <ResponsiveFormSheet
        open={chequeTarget !== null}
        title={t('billing.updateChequeStatus')}
        isModal={isModal}
        saving={chequeSaving}
        submitLabel={t('common.save')}
        onCancel={() => setChequeTarget(null)}
        onSubmit={() => void handleSubmitChequeEvent()}
      >
        <Space direction="vertical" size={12} style={{ width: '100%' }}>
          <div>
            <Typography.Text>{t('billing.chequeNextStatus')}</Typography.Text>
            <Select<ChequeStatus>
              virtual={false}
              value={chequeNextStatus}
              onChange={(val) => {
                setChequeNextStatus(val);
                setChequeBounceError(null);
              }}
              style={{ width: '100%' }}
              options={nextChequeStatuses(chequeTarget?.currentChequeStatus).map((status) => ({
                value: status,
                label: t('billing.chequeStatuses.' + status),
              }))}
            />
          </div>
          {chequeNextStatus === 'bounced' && (
            <div>
              <Typography.Text>{t('billing.chequeBounceReason')}</Typography.Text>
              <Input.TextArea
                rows={3}
                data-testid="cheque-bounce-reason"
                status={chequeBounceError ? 'error' : undefined}
                value={chequeBounceReason}
                placeholder={t('billing.chequeBounceReasonPlaceholder')}
                onChange={(e) => {
                  setChequeBounceReason(e.target.value);
                  if (chequeBounceError) {
                    setChequeBounceError(null);
                  }
                }}
              />
              {chequeBounceError && (
                <Typography.Text type="danger">{chequeBounceError}</Typography.Text>
              )}
            </div>
          )}
        </Space>
      </ResponsiveFormSheet>

      {/* Authorize Credit Form (SM) */}
      <ResponsiveFormSheet
        open={creditOpen}
        title={t('billing.authorizeCredit')}
        isModal={isModal}
        saving={creditSaving}
        submitLabel={t('billing.authorizeCredit')}
        onCancel={() => setCreditOpen(false)}
        onSubmit={() => void handleSubmitCredit()}
      >
        <Space direction="vertical" size={12} style={{ width: '100%' }}>
          <div>
            <Typography.Text>{t('billing.creditAmount')}</Typography.Text>
            <Input
              inputMode="decimal"
              value={creditAmount}
              onChange={(e) => setCreditAmount(e.target.value)}
            />
          </div>
          <div>
            <Typography.Text>{t('billing.creditDueDate')}</Typography.Text>
            <Input
              type="date"
              data-testid="credit-due-date"
              value={creditDueDate}
              onChange={(e) => setCreditDueDate(e.target.value)}
            />
          </div>
          <div>
            <Typography.Text>{t('billing.creditNote')}</Typography.Text>
            <Input.TextArea
              rows={2}
              value={creditNote}
              onChange={(e) => setCreditNote(e.target.value)}
            />
          </div>
        </Space>
      </ResponsiveFormSheet>

      {/* Refund Decision Form (Accountant) */}
      <ResponsiveFormSheet
        open={refundOpen}
        title={t('billing.refundDecisionTitle')}
        isModal={isModal}
        saving={refundSaving}
        submitLabel={t('common.save')}
        onCancel={() => setRefundOpen(false)}
        onSubmit={() => void handleSubmitRefundDecision()}
      >
        <Space direction="vertical" size={12} style={{ width: '100%' }}>
          <div>
            <Typography.Text>{t('billing.decision')}</Typography.Text>
            <Select<RefundDecisionType>
              virtual={false}
              value={refundDecision}
              onChange={(val) => setRefundDecision(val)}
              style={{ width: '100%' }}
              options={[
                { value: 'refund', label: t('billing.refundDecisions.refund') },
                { value: 'retain', label: t('billing.refundDecisions.retain') },
              ]}
            />
          </div>
          {refundDecision === 'refund' && (
            <div>
              <Typography.Text>{t('billing.refundPayment')}</Typography.Text>
              <Select<string>
                virtual={false}
                allowClear
                placeholder={t('billing.noRefundPayment')}
                value={refundPaymentId}
                onChange={(val) => setRefundPaymentId(val)}
                style={{ width: '100%' }}
                options={billing.payments
                  .filter((p) => p.amount < 0)
                  .map((p) => ({
                    value: p.id,
                    label: `${p.reference} (${p.amount})`,
                  }))}
              />
            </div>
          )}
          <div>
            <Typography.Text>{t('billing.reason')}</Typography.Text>
            <Input.TextArea
              rows={3}
              value={refundReason}
              onChange={(e) => setRefundReason(e.target.value)}
            />
          </div>
        </Space>
      </ResponsiveFormSheet>
    </div>
  );
}
