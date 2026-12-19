import { DeleteOutlined, PlusOutlined } from '@ant-design/icons';
import {
  Alert,
  App as AntApp,
  Button,
  Card,
  Descriptions,
  Form,
  Input,
  InputNumber,
  Select,
  Space,
  Switch,
  Tag,
  Typography,
} from 'antd';
import type { ReactNode } from 'react';
import { useEffect, useId, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router';
import { listClients } from '../../api/clients';
import {
  depositGates,
  garmentSizes,
  orderLineKinds,
  orderPriorities,
  paymentTermsList,
} from '../../api/contracts';
import type {
  Client,
  CreateOrder,
  DepositGate,
  OrderCategory,
  OrderDetail,
  OrderLineInput,
  OrderLineKind,
  OrderPriority,
  PaymentTerms,
  StoredFile,
} from '../../api/contracts';
import { ApiError } from '../../api/errors';
import { createOrder, updateOrder } from '../../api/orders';
import { DualDatePicker } from '../../components/DualDatePicker';
import { MobileActionBar } from '../../components/MobileActionBar';
import { Money } from '../../components/Money';
import { ProofUploadPanel } from '../../components/ProofUploadPanel';
import { useMediaQuery } from '../../components/useMediaQuery';

type CustomSizeRow = {
  name?: string;
  quantity?: number | null;
};

type OrderLineFormValue = {
  kind: OrderLineKind;
  description: string;
  quantity: number | null;
  unit: string;
  unitPrice: number | null;
  sizes?: Record<string, number | null | undefined>;
  customSizes?: CustomSizeRow[];
};

export type OrderFormValues = {
  clientId?: string;
  title: string;
  description?: string;
  deadline: string;
  priority: OrderPriority;
  sampleRequired: boolean;
  paymentTerms: PaymentTerms;
  depositPercent: number;
  depositGate: DepositGate;
  discount: number;
  lines: OrderLineFormValue[];
};

function SizeGridContainer({ children }: { children: ReactNode }) {
  return <>{children}</>;
}

function createEmptyLine(kind: OrderLineKind = 'print'): OrderLineFormValue {
  return {
    kind,
    description: '',
    quantity: 1,
    unit: 'pcs',
    unitPrice: 0,
    sizes: {},
    customSizes: [],
  };
}

function buildSizeBreakdown(line: OrderLineFormValue): Record<string, number> | null {
  if (line.kind !== 'garment') {
    return null;
  }
  const result: Record<string, number> = {};
  for (const size of garmentSizes) {
    const qty = Number(line.sizes?.[size] ?? 0);
    if (qty > 0) {
      result[size] = qty;
    }
  }
  for (const row of line.customSizes ?? []) {
    const name = row?.name?.trim();
    const qty = Number(row?.quantity ?? 0);
    if (name && qty > 0) {
      result[name] = (result[name] ?? 0) + qty;
    }
  }
  return Object.keys(result).length > 0 ? result : null;
}

function computeSizeSum(line: OrderLineFormValue | undefined): number {
  if (!line) {
    return 0;
  }
  let sum = 0;
  for (const size of garmentSizes) {
    sum += Number(line.sizes?.[size] ?? 0);
  }
  for (const row of line.customSizes ?? []) {
    const name = row?.name?.trim();
    if (name) {
      sum += Number(row?.quantity ?? 0);
    }
  }
  return Math.round(sum * 1000) / 1000;
}

function deriveCategory(lines: OrderLineFormValue[] | undefined): OrderCategory | null {
  if (!lines || lines.length === 0) {
    return null;
  }
  const hasPrint = lines.some((l) => l?.kind === 'print');
  const hasGarment = lines.some((l) => l?.kind === 'garment');
  if (hasPrint && hasGarment) {
    return 'mixed';
  }
  if (hasGarment) {
    return 'garment';
  }
  if (hasPrint) {
    return 'printing';
  }
  return null;
}

function roundMoney(value: number): number {
  return Math.round((value + Number.EPSILON) * 100) / 100;
}

function toInitialValues(order?: OrderDetail): OrderFormValues {
  if (!order) {
    return {
      title: '',
      description: '',
      deadline: '',
      priority: 'normal',
      sampleRequired: true,
      paymentTerms: 'onDelivery',
      depositPercent: 50,
      depositGate: 'beforeProduction',
      discount: 0,
      lines: [createEmptyLine('print')],
    };
  }

  const standardSet = new Set<string>(garmentSizes);
  return {
    clientId: order.clientId,
    title: order.title,
    description: order.specifications?.description ?? '',
    deadline: order.deadline,
    priority: order.priority,
    sampleRequired: order.sampleRequired,
    paymentTerms: order.paymentTerms,
    depositPercent: order.depositPercent,
    depositGate: order.depositGate,
    discount: order.discount ?? 0,
    lines: order.lines.map((line) => {
      const sizes: Record<string, number> = {};
      const customSizes: CustomSizeRow[] = [];
      for (const [key, val] of Object.entries(line.sizeBreakdown ?? {})) {
        if (standardSet.has(key)) {
          sizes[key] = val;
        } else {
          customSizes.push({ name: key, quantity: val });
        }
      }
      return {
        kind: line.kind,
        description: line.description,
        quantity: line.quantity,
        unit: line.unit,
        unitPrice: line.unitPrice ?? 0,
        sizes,
        customSizes,
      };
    }),
  };
}

export function OrderForm({ order }: { order?: OrderDetail }) {
  const { t } = useTranslation();
  const { message } = AntApp.useApp();
  const navigate = useNavigate();
  const formId = useId();
  const desktop = useMediaQuery('(min-width: 768px)');
  const [form] = Form.useForm<OrderFormValues>();
  const [clients, setClients] = useState<Client[]>([]);
  const [clientSearch, setClientSearch] = useState('');
  const [loadingClients, setLoadingClients] = useState(false);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [attachments, setAttachments] = useState<StoredFile[]>([]);

  const watchedLines = Form.useWatch('lines', form);
  const watchedPaymentTerms = Form.useWatch('paymentTerms', form);
  const watchedDiscount = Form.useWatch('discount', form);

  const initialValues = useMemo(() => toInitialValues(order), [order]);
  const derivedCategory = useMemo(() => deriveCategory(watchedLines), [watchedLines]);

  const quotationPreview = useMemo(() => {
    const subtotal = (watchedLines ?? []).reduce((sum, line) => {
      const qty = Number(line?.quantity ?? 0);
      const price = Number(line?.unitPrice ?? 0);
      if (!Number.isFinite(qty) || !Number.isFinite(price)) {
        return sum;
      }
      return roundMoney(sum + roundMoney(qty * price));
    }, 0);
    const discount = Number(watchedDiscount ?? 0);
    const total = roundMoney(Math.max(0, subtotal - (Number.isFinite(discount) ? discount : 0)));
    return { subtotal, discount: Number.isFinite(discount) ? discount : 0, total };
  }, [watchedLines, watchedDiscount]);

  useEffect(() => {
    let active = true;
    setLoadingClients(true);
    const params = new URLSearchParams({ page: '1', pageSize: '50' });
    if (clientSearch.trim()) {
      params.set('q', clientSearch.trim());
    }
    listClients(params)
      .then((page) => {
        if (active) {
          setClients(page.items);
        }
      })
      .catch(() => {
        // Ignore transient search errors; user can retry search
      })
      .finally(() => {
        if (active) {
          setLoadingClients(false);
        }
      });
    return () => {
      active = false;
    };
  }, [clientSearch]);

  const clientOptions = useMemo(() => {
    const options = clients.map((client) => ({
      value: client.id,
      label: client.name,
    }));
    if (order && !options.some((opt) => opt.value === order.clientId)) {
      options.unshift({ value: order.clientId, label: order.clientName });
    }
    return options;
  }, [clients, order]);

  const requiredRule = { required: true, message: t('common.required') };

  async function handleFinish(values: OrderFormValues) {
    setPending(true);
    setError(null);
    try {
      const lines: OrderLineInput[] = (values.lines ?? []).map((line) => ({
        kind: line.kind,
        description: line.description.trim(),
        quantity: Number(line.quantity ?? 0),
        unit: line.unit.trim(),
        unitPrice: Number(line.unitPrice ?? 0),
        sizeBreakdown: buildSizeBreakdown(line),
      }));

      const existingIds = order?.specifications?.attachmentIds ?? [];
      const attachmentIds = [...new Set([...existingIds, ...attachments.map((file) => file.id)])];

      const payload: CreateOrder = {
        clientId: values.clientId!,
        title: values.title.trim(),
        specifications: {
          description: values.description?.trim() || null,
          attachmentIds: attachmentIds.length > 0 ? attachmentIds : null,
        },
        deadline: values.deadline,
        priority: values.priority,
        paymentTerms: values.paymentTerms,
        depositPercent: values.paymentTerms === 'deposit' ? Number(values.depositPercent ?? 50) : 50,
        depositGate: values.depositGate,
        sampleRequired: values.sampleRequired,
        discount: Number(values.discount ?? 0),
        lines,
      };

      const saved = order
        ? await updateOrder(order.id, { ...payload, rowVersion: order.rowVersion })
        : await createOrder(payload);

      void message.success(t('orders.saved'));
      void navigate('/orders/' + saved.id);
    } catch (failure) {
      if (failure instanceof ApiError && failure.errors) {
        const directFields = new Set([
          'clientId',
          'title',
          'deadline',
          'priority',
          'paymentTerms',
          'depositPercent',
          'depositGate',
          'discount',
        ]);
        const fieldErrors = Object.entries(failure.errors)
          .filter(([field]) => directFields.has(field))
          .map(([field, messages]) => ({
            name: field as keyof OrderFormValues,
            errors: messages,
          }));
        if (fieldErrors.length > 0) {
          form.setFields(fieldErrors);
        }
        const extraErrors = Object.entries(failure.errors)
          .filter(([field]) => !directFields.has(field))
          .flatMap(([, messages]) => messages);
        setError(extraErrors[0] ?? failure.message);
      } else {
        setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
      }
    } finally {
      setPending(false);
    }
  }

  const saveButton = (
    <Button
      data-testid="order-save"
      type="primary"
      size="large"
      block={!desktop}
      loading={pending}
      htmlType="submit"
      form={formId}
    >
      {t('common.save')}
    </Button>
  );

  return (
    <div className="order-form-page">
      {error && <Alert className="form-notice" showIcon type="error" message={error} />}
      <Form<OrderFormValues>
        id={formId}
        form={form}
        layout="vertical"
        initialValues={initialValues}
        onFinish={(values) => void handleFinish(values)}
      >
        <div className="page-stack">
          <Card
            title={t('orders.details')}
            extra={(
              <Space>
                <Typography.Text type="secondary">{t('orders.fields.category')}</Typography.Text>
                <Tag data-testid="order-category">
                  {derivedCategory ? t('orders.categories.' + derivedCategory) : '—'}
                </Tag>
              </Space>
            )}
          >
            <div className="user-form-grid">
              <Form.Item name="clientId" label={t('orders.fields.client')} rules={[requiredRule]}>
                <Select<string>
                  data-testid="order-form-client"
                  showSearch
                  filterOption={false}
                  virtual={false}
                  size="large"
                  loading={loadingClients}
                  placeholder={t('orders.fields.client')}
                  options={clientOptions}
                  onSearch={setClientSearch}
                />
              </Form.Item>
              <Form.Item name="title" label={t('orders.fields.title')} rules={[requiredRule]}>
                <Input data-testid="order-form-title" size="large" maxLength={256} />
              </Form.Item>
              <Form.Item name="deadline" label={t('orders.fields.deadline')} rules={[requiredRule]}>
                <DualDatePicker testId="order-form-deadline" />
              </Form.Item>
              <div className="order-meta-stack">
                <Form.Item name="priority" label={t('orders.fields.priority')} rules={[requiredRule]}>
                  <Select<OrderPriority>
                    data-testid="order-form-priority"
                    size="large"
                    virtual={false}
                    options={orderPriorities.map((value) => ({
                      value,
                      label: t('orders.priorities.' + value),
                    }))}
                  />
                </Form.Item>
                <Form.Item
                  name="sampleRequired"
                  label={t('orders.fields.sampleRequired')}
                  valuePropName="checked"
                >
                  <Switch data-testid="order-form-sample-required" />
                </Form.Item>
              </div>
            </div>
            <Form.Item name="description" label={t('orders.fields.description')}>
              <Input.TextArea rows={3} maxLength={4000} />
            </Form.Item>
          </Card>

          <Card title={t('orders.lines.title')}>
            <Form.List
              name="lines"
              rules={[
                {
                  validator: async (_, lines: OrderLineFormValue[] | undefined) => {
                    if (!lines || !lines.some((l) => l?.kind === 'print' || l?.kind === 'garment')) {
                      throw new Error(t('orders.validation.linesRequired'));
                    }
                  },
                },
              ]}
            >
              {(fields, { add, remove }, { errors }) => (
                <div className="order-lines-stack">
                  {fields.map((field, index) => {
                    const line = watchedLines?.[field.name];
                    const isGarment = line?.kind === 'garment';
                    const lineTotal = roundMoney(
                      Number(line?.quantity ?? 0) * Number(line?.unitPrice ?? 0),
                    );
                    const allocated = computeSizeSum(line);

                    return (
                      <Card
                        key={field.key}
                        size="small"
                        className="order-line-card"
                        data-testid="order-line-card"
                        title={t('orders.lines.lineLabel', { index: index + 1 })}
                        extra={(
                          <Space>
                            <Money value={lineTotal} />
                            {fields.length > 1 && (
                              <Button
                                type="text"
                                danger
                                size="large"
                                icon={<DeleteOutlined />}
                                aria-label={t('orders.lines.remove')}
                                onClick={() => remove(field.name)}
                              />
                            )}
                          </Space>
                        )}
                      >
                        <div className="order-line-grid">
                          <Form.Item
                            name={[field.name, 'kind']}
                            label={t('orders.lines.kind')}
                            rules={[requiredRule]}
                          >
                            <Select<OrderLineKind>
                              data-testid="order-line-kind"
                              size="large"
                              virtual={false}
                              options={orderLineKinds.map((value) => ({
                                value,
                                label: t('orders.lineKinds.' + value),
                              }))}
                            />
                          </Form.Item>
                          <Form.Item
                            name={[field.name, 'description']}
                            label={t('orders.lines.description')}
                            rules={[requiredRule]}
                          >
                            <Input data-testid="order-line-description" size="large" maxLength={512} />
                          </Form.Item>
                          <Form.Item
                            name={[field.name, 'quantity']}
                            label={t('orders.lines.quantity')}
                            rules={[requiredRule]}
                          >
                            <InputNumber
                              data-testid="order-line-quantity"
                              size="large"
                              min={0.001}
                              step={1}
                              style={{ width: '100%' }}
                            />
                          </Form.Item>
                          <Form.Item
                            name={[field.name, 'unit']}
                            label={t('orders.lines.unit')}
                            rules={[requiredRule]}
                          >
                            <Input data-testid="order-line-unit" size="large" maxLength={64} />
                          </Form.Item>
                          <Form.Item
                            name={[field.name, 'unitPrice']}
                            label={t('orders.lines.unitPrice')}
                            rules={[requiredRule]}
                          >
                            <InputNumber
                              data-testid="order-line-unit-price"
                              size="large"
                              min={0}
                              step={1}
                              style={{ width: '100%' }}
                            />
                          </Form.Item>
                        </div>

                        {isGarment && (
                          <Form.Item
                            label={(
                              <Space wrap>
                                <span>{t('orders.lines.sizeBreakdown')}</span>
                                <Typography.Text type="secondary">
                                  {t('orders.lines.sizesSum', {
                                    sum: allocated,
                                    total: Number(line?.quantity ?? 0),
                                  })}
                                </Typography.Text>
                              </Space>
                            )}
                            name={[field.name, 'sizeCheck' as keyof OrderLineFormValue]}
                            dependencies={[
                              ['lines', field.name, 'quantity'],
                              ['lines', field.name, 'sizes'],
                              ['lines', field.name, 'customSizes'],
                            ]}
                            rules={[
                              {
                                validator: () => {
                                  const current = form.getFieldValue(['lines', field.name]) as
                                    | OrderLineFormValue
                                    | undefined;
                                  if (!current || current.kind !== 'garment') {
                                    return Promise.resolve();
                                  }
                                  const qty = Number(current.quantity ?? 0);
                                  const sum = computeSizeSum(current);
                                  if (sum <= 0 || Math.abs(sum - qty) > 0.0001) {
                                    return Promise.reject(
                                      new Error(t('orders.validation.sizeBreakdownRequired')),
                                    );
                                  }
                                  return Promise.resolve();
                                },
                              },
                            ]}
                          >
                            <SizeGridContainer>
                              <div className="order-sizes-wrapper">
                                <div data-testid="order-line-sizes" className="order-sizes-grid">
                                  {garmentSizes.map((size) => (
                                    <div className="order-size-cell" key={size}>
                                      <Typography.Text type="secondary">{size}</Typography.Text>
                                      <Form.Item name={[field.name, 'sizes', size]} noStyle>
                                        <InputNumber
                                          data-testid={`order-size-${size}`}
                                          aria-label={size}
                                          size="large"
                                          min={0}
                                          precision={3}
                                          style={{ width: '100%' }}
                                        />
                                      </Form.Item>
                                    </div>
                                  ))}
                                </div>

                                <Form.List name={[field.name, 'customSizes']}>
                                  {(customFields, customOps) => (
                                    <div className="order-custom-sizes">
                                      {customFields.map((customField) => (
                                        <div key={customField.key} className="order-custom-size-row">
                                          <Form.Item name={[customField.name, 'name']} noStyle>
                                            <Input
                                              size="large"
                                              placeholder={t('orders.lines.customSize')}
                                            />
                                          </Form.Item>
                                          <Form.Item name={[customField.name, 'quantity']} noStyle>
                                            <InputNumber
                                              size="large"
                                              min={0}
                                              precision={3}
                                              placeholder={t('orders.lines.quantity')}
                                              style={{ width: '100%' }}
                                            />
                                          </Form.Item>
                                          <Button
                                            type="text"
                                            danger
                                            size="large"
                                            icon={<DeleteOutlined />}
                                            aria-label={t('orders.lines.remove')}
                                            onClick={() => customOps.remove(customField.name)}
                                          />
                                        </div>
                                      ))}
                                      <Button
                                        type="dashed"
                                        size="large"
                                        icon={<PlusOutlined />}
                                        onClick={() => customOps.add({ name: '', quantity: 0 })}
                                      >
                                        {t('orders.lines.addSize')}
                                      </Button>
                                    </div>
                                  )}
                                </Form.List>
                              </div>
                            </SizeGridContainer>
                          </Form.Item>
                        )}
                      </Card>
                    );
                  })}
                  <Form.ErrorList errors={errors} />
                  <Button
                    data-testid="order-line-add"
                    type="dashed"
                    size="large"
                    block={!desktop}
                    icon={<PlusOutlined />}
                    onClick={() => add(createEmptyLine('print'))}
                  >
                    {t('orders.lines.add')}
                  </Button>
                </div>
              )}
            </Form.List>
          </Card>

          <Card title={t('orders.quotation')}>
            <div className="user-form-grid">
              <Form.Item
                name="paymentTerms"
                label={t('orders.fields.paymentTerms')}
                rules={[requiredRule]}
              >
                <Select<PaymentTerms>
                  data-testid="order-form-payment-terms"
                  size="large"
                  virtual={false}
                  options={paymentTermsList.map((value) => ({
                    value,
                    label: t('orders.paymentTerms.' + value),
                  }))}
                />
              </Form.Item>
              <Form.Item
                name="discount"
                label={t('orders.fields.discount')}
                rules={[
                  {
                    validator: (_, value: number | null | undefined) => {
                      const discount = Number(value ?? 0);
                      if (discount > quotationPreview.subtotal) {
                        return Promise.reject(new Error(t('orders.validation.discountExceeded')));
                      }
                      return Promise.resolve();
                    },
                  },
                ]}
              >
                <InputNumber
                  data-testid="order-form-discount"
                  size="large"
                  min={0}
                  step={10}
                  style={{ width: '100%' }}
                />
              </Form.Item>

              {watchedPaymentTerms === 'deposit' && (
                <>
                  <Form.Item
                    name="depositPercent"
                    label={t('orders.fields.depositPercent')}
                    rules={[
                      requiredRule,
                      {
                        type: 'number',
                        min: 1,
                        max: 100,
                        message: t('orders.validation.depositRange'),
                      },
                    ]}
                  >
                    <InputNumber
                      data-testid="order-form-deposit-percent"
                      size="large"
                      min={1}
                      max={100}
                      style={{ width: '100%' }}
                    />
                  </Form.Item>
                  <Form.Item
                    name="depositGate"
                    label={t('orders.fields.depositGate')}
                    rules={[requiredRule]}
                  >
                    <Select<DepositGate>
                      data-testid="order-form-deposit-gate"
                      size="large"
                      virtual={false}
                      options={depositGates.map((value) => ({
                        value,
                        label: t('orders.depositGates.' + value),
                      }))}
                    />
                  </Form.Item>
                </>
              )}
            </div>

            <Descriptions column={{ xs: 1, md: 3 }} size="small">
              <Descriptions.Item label={t('orders.fields.subtotal')}>
                <Money value={quotationPreview.subtotal} />
              </Descriptions.Item>
              <Descriptions.Item label={t('orders.fields.discount')}>
                <Money value={quotationPreview.discount} />
              </Descriptions.Item>
              <Descriptions.Item label={t('orders.fields.totalAmount')}>
                <Typography.Text strong>
                  <Money value={quotationPreview.total} />
                </Typography.Text>
              </Descriptions.Item>
            </Descriptions>
          </Card>

          <Card size="small" title={t('orders.attachmentsTitle')}>
            <Space direction="vertical" size={12} style={{ width: '100%' }}>
              <Typography.Text type="secondary">{t('orders.attachmentsStub')}</Typography.Text>
              <ProofUploadPanel
                value={attachments}
                onChange={setAttachments}
                inputTestId="order-attachments-upload"
                listTestId="order-attachments-list"
              />
            </Space>
          </Card>

          {desktop && <div className="order-form-actions">{saveButton}</div>}
        </div>
      </Form>
      {!desktop && <MobileActionBar>{saveButton}</MobileActionBar>}
    </div>
  );
}
