import { DeleteOutlined, PlusOutlined, SaveOutlined } from '@ant-design/icons';
import {
  Alert,
  App as AntApp,
  Button,
  Card,
  Empty,
  Input,
  Modal,
  Progress,
  Select,
  Space,
  Spin,
  Table,
  Tag,
  Typography,
} from 'antd';
import type { TableProps } from 'antd';
import { useCallback, useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { Item } from '../api/contracts';
import { listItems } from '../api/items';
import {
  getOrderMaterials,
  getOrderMaterialUsage,
  recordClientMaterialReceipt,
  replaceOrderMaterials,
} from '../api/materials';
import type {
  MaterialLineInput,
  MaterialRequirementDto,
  MaterialSource,
  MaterialStage,
  MaterialUsageLineDto,
  OrderMaterialsDto,
  OrderMaterialUsageDto,
} from '../api/materials';
import { useSession } from '../api/session';
import { useMediaQuery } from './useMediaQuery';

interface EditableMaterialLine {
  key: string;
  id: string | null;
  orderLineId: string | null;
  itemId: string | null;
  itemCode: string | null;
  itemNameEn: string | null;
  itemNameAm: string | null;
  description: string;
  quantity: string;
  unit: string;
  source: MaterialSource;
  stage: MaterialStage;
  reservedQty: number;
  receivedQty: number;
  isFullyReceived: boolean;
  receipts: MaterialRequirementDto['receipts'];
}

interface OrderMaterialsTabProps {
  orderId: string;
  onOrderUpdated?: () => void;
}

function toCamelKey(value: string): string {
  if (!value) return value;
  return value.charAt(0).toLowerCase() + value.slice(1);
}

function normalizeSource(value: string): MaterialSource {
  return value.toLowerCase() === 'client' ? 'Client' : 'Taza';
}

function normalizeStage(value: string): MaterialStage {
  return value.toLowerCase() === 'sample' ? 'Sample' : 'Production';
}

function formatQty(value: number): string {
  return Number.isInteger(value) ? String(value) : String(Number(value.toFixed(4)));
}

function materialStatusColor(status: string): string {
  switch (status.toLowerCase()) {
    case 'ready':
      return 'success';
    case 'external':
      return 'cyan';
    case 'shortage':
      return 'error';
    case 'awaitingclientmaterial':
      return 'warning';
    default:
      return 'default';
  }
}

function toEditableLine(dto: MaterialRequirementDto): EditableMaterialLine {
  return {
    key: dto.id,
    id: dto.id,
    orderLineId: dto.orderLineId,
    itemId: dto.itemId,
    itemCode: dto.itemCode,
    itemNameEn: dto.itemNameEn,
    itemNameAm: dto.itemNameAm,
    description: dto.description,
    quantity: formatQty(dto.quantity),
    unit: dto.unit,
    source: normalizeSource(dto.source),
    stage: normalizeStage(dto.stage),
    reservedQty: dto.reservedQty,
    receivedQty: dto.receivedQty,
    isFullyReceived: dto.isFullyReceived,
    receipts: dto.receipts,
  };
}

let draftCounter = 0;

function createDraftLine(): EditableMaterialLine {
  draftCounter += 1;
  return {
    key: `draft-${draftCounter}`,
    id: null,
    orderLineId: null,
    itemId: null,
    itemCode: null,
    itemNameEn: null,
    itemNameAm: null,
    description: '',
    quantity: '',
    unit: '',
    source: 'Taza',
    stage: 'Production',
    reservedQty: 0,
    receivedQty: 0,
    isFullyReceived: false,
    receipts: [],
  };
}

export function OrderMaterialsTab({ orderId, onOrderUpdated }: OrderMaterialsTabProps) {
  const { t, i18n } = useTranslation();
  const { message } = AntApp.useApp();
  const { user } = useSession();
  const desktop = useMediaQuery('(min-width: 992px)');
  const isAm = i18n.language.startsWith('am');

  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [materials, setMaterials] = useState<OrderMaterialsDto | null>(null);
  const [usage, setUsage] = useState<OrderMaterialUsageDto | null>(null);
  const [lines, setLines] = useState<EditableMaterialLine[]>([]);
  const [items, setItems] = useState<Item[]>([]);

  const [receiptTarget, setReceiptTarget] = useState<EditableMaterialLine | null>(null);
  const [receiptQty, setReceiptQty] = useState('');
  const [receiptNote, setReceiptNote] = useState('');
  const [receiptSaving, setReceiptSaving] = useState(false);

  const hasDefinePermission = user?.permissions.includes('orders.define-materials') ?? false;
  const canReceiveClient = user?.permissions.includes('orders.receive-client-material') ?? false;
  const canEdit = hasDefinePermission && !(materials?.isLocked ?? false);

  const loadMaterials = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const [data, usageData] = await Promise.all([
        getOrderMaterials(orderId),
        getOrderMaterialUsage(orderId).catch(() => null),
      ]);
      setMaterials(data);
      setUsage(usageData);
      setLines(data.lines.map(toEditableLine));
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setLoading(false);
    }
  }, [orderId, t]);

  useEffect(() => {
    void loadMaterials();
  }, [loadMaterials]);

  useEffect(() => {
    if (!hasDefinePermission) {
      return;
    }
    let cancelled = false;
    void (async () => {
      try {
        const params = new URLSearchParams({ pageSize: '100', active: 'true' });
        const page = await listItems(params);
        if (!cancelled) {
          setItems(page.items);
        }
      } catch {
        // Non-blocking: existing lines remain viewable.
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [hasDefinePermission]);

  const itemOptions = useMemo(
    () =>
      items.map((item) => ({
        value: item.id,
        label: `${item.code} — ${isAm ? item.nameAm : item.nameEn}`,
        item,
      })),
    [items, isAm],
  );

  function updateLine(key: string, patch: Partial<EditableMaterialLine>) {
    setLines((prev) => prev.map((line) => (line.key === key ? { ...line, ...patch } : line)));
  }

  function removeLine(key: string) {
    setLines((prev) => prev.filter((line) => line.key !== key));
  }

  function addLine() {
    setLines((prev) => [...prev, createDraftLine()]);
  }

  function handleSourceChange(key: string, source: MaterialSource) {
    if (source === 'Client') {
      updateLine(key, { source, itemId: null, itemCode: null, itemNameEn: null, itemNameAm: null });
    } else {
      updateLine(key, { source });
    }
  }

  function handleItemChange(key: string, itemId: string) {
    const selected = items.find((item) => item.id === itemId);
    if (!selected) {
      return;
    }
    updateLine(key, {
      itemId: selected.id,
      itemCode: selected.code,
      itemNameEn: selected.nameEn,
      itemNameAm: selected.nameAm,
      unit: selected.unit,
      description: isAm ? selected.nameAm : selected.nameEn,
    });
  }

  async function handleSave() {
    const payloadLines: MaterialLineInput[] = [];
    for (const line of lines) {
      const qty = Number(line.quantity);
      if (!Number.isFinite(qty) || qty <= 0) {
        void message.error(t('orders.materials.validation.quantityPositive'));
        return;
      }
      if (line.source === 'Taza' && !line.itemId) {
        void message.error(t('orders.materials.validation.itemRequired'));
        return;
      }
      if (line.source === 'Client' && !line.description.trim()) {
        void message.error(t('orders.materials.validation.descriptionRequired'));
        return;
      }
      if (!line.unit.trim()) {
        void message.error(t('orders.materials.validation.unitRequired'));
        return;
      }

      payloadLines.push({
        id: line.id,
        orderLineId: line.orderLineId,
        itemId: line.source === 'Taza' ? line.itemId : null,
        description: line.description.trim(),
        quantity: qty,
        unit: line.unit.trim(),
        source: line.source,
        stage: line.stage,
      });
    }

    setSaving(true);
    try {
      const updated = await replaceOrderMaterials(orderId, { lines: payloadLines });
      setMaterials(updated);
      setLines(updated.lines.map(toEditableLine));
      void message.success(t('orders.materials.saved'));
      onOrderUpdated?.();
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setSaving(false);
    }
  }

  function openReceiptDialog(line: EditableMaterialLine) {
    const needed = Number(line.quantity) || 0;
    const remaining = Math.max(0, needed - line.receivedQty);
    setReceiptTarget(line);
    setReceiptQty(remaining > 0 ? formatQty(remaining) : '');
    setReceiptNote('');
  }

  function closeReceiptDialog() {
    setReceiptTarget(null);
    setReceiptQty('');
    setReceiptNote('');
  }

  async function handleSubmitReceipt() {
    if (!receiptTarget || !receiptTarget.id) {
      return;
    }
    const qty = Number(receiptQty);
    if (!Number.isFinite(qty) || qty <= 0) {
      void message.error(t('orders.materials.validation.qtyReceivedPositive'));
      return;
    }

    setReceiptSaving(true);
    try {
      const updated = await recordClientMaterialReceipt(orderId, receiptTarget.id, {
        qtyReceived: qty,
        conditionNote: receiptNote.trim() || null,
      });
      setMaterials(updated);
      setLines(updated.lines.map(toEditableLine));
      closeReceiptDialog();
      void message.success(t('orders.materials.receipt.saved'));
      onOrderUpdated?.();
    } catch (failure) {
      void message.error(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setReceiptSaving(false);
    }
  }

  function lineLabel(line: EditableMaterialLine): string {
    if (line.source === 'Taza' && line.itemCode) {
      const name = isAm ? (line.itemNameAm ?? line.itemNameEn) : (line.itemNameEn ?? line.itemNameAm);
      return name ? `${line.itemCode} — ${name}` : line.itemCode;
    }
    return line.description;
  }

  function renderProgress(line: EditableMaterialLine, index: number) {
    const needed = Number(line.quantity) || 0;
    const fulfilled = line.source === 'Client' ? line.receivedQty : line.reservedQty;
    const percent = needed > 0 ? Math.min(100, Math.round((fulfilled / needed) * 100)) : 0;
    const status =
      needed > 0 && fulfilled >= needed
        ? 'success'
        : line.source === 'Taza'
          ? 'exception'
          : 'active';

    return (
      <div data-testid={`material-reserved-${index}`} style={{ minWidth: desktop ? 140 : undefined }}>
        <Progress
          percent={percent}
          size="small"
          status={status}
          showInfo={false}
          style={{ marginBottom: 2 }}
        />
        <Typography.Text type="secondary">
          {`${formatQty(fulfilled)}/${formatQty(needed)}`}
        </Typography.Text>
      </div>
    );
  }

  function renderReceiptButton(line: EditableMaterialLine) {
    if (line.source !== 'Client' || !line.id || !canReceiveClient) {
      return null;
    }
    return (
      <Button
        size={desktop ? 'middle' : 'large'}
        data-testid="client-receipt"
        block={!desktop}
        onClick={() => openReceiptDialog(line)}
      >
        {t('orders.materials.recordReceipt')}
      </Button>
    );
  }

  const columns: NonNullable<TableProps<EditableMaterialLine>['columns']> = [
    {
      title: t('orders.materials.fields.source'),
      key: 'source',
      width: 120,
      render: (_, line) =>
        canEdit ? (
          <Select<MaterialSource>
            value={line.source}
            onChange={(value) => handleSourceChange(line.key, value)}
            style={{ width: '100%' }}
            options={[
              { value: 'Taza', label: t('orders.materials.sources.taza') },
              { value: 'Client', label: t('orders.materials.sources.client') },
            ]}
          />
        ) : (
          <Tag>{t('orders.materials.sources.' + toCamelKey(line.source))}</Tag>
        ),
    },
    {
      title: t('orders.materials.fields.item'),
      key: 'item',
      render: (_, line) => {
        if (!canEdit) {
          return <Typography.Text strong>{lineLabel(line)}</Typography.Text>;
        }
        if (line.source === 'Taza') {
          return (
            <Select
              showSearch
              optionFilterProp="label"
              value={line.itemId ?? undefined}
              placeholder={t('orders.materials.fields.itemPlaceholder')}
              onChange={(value: string) => handleItemChange(line.key, value)}
              options={itemOptions}
              style={{ width: '100%', minWidth: 190 }}
            />
          );
        }
        return (
          <Input
            value={line.description}
            placeholder={t('orders.materials.fields.descriptionPlaceholder')}
            onChange={(e) => updateLine(line.key, { description: e.target.value })}
          />
        );
      },
    },
    {
      title: t('orders.materials.fields.quantity'),
      key: 'quantity',
      width: 115,
      render: (_, line) =>
        canEdit ? (
          <Input
            inputMode="decimal"
            value={line.quantity}
            onChange={(e) => updateLine(line.key, { quantity: e.target.value })}
          />
        ) : (
          `${line.quantity} ${line.unit}`
        ),
    },
    {
      title: t('orders.materials.fields.unit'),
      key: 'unit',
      width: 100,
      render: (_, line) =>
        canEdit ? (
          <Input
            value={line.unit}
            placeholder={t('orders.materials.fields.unitPlaceholder')}
            onChange={(e) => updateLine(line.key, { unit: e.target.value })}
          />
        ) : (
          line.unit
        ),
    },
    {
      title: t('orders.materials.fields.stage'),
      key: 'stage',
      width: 130,
      render: (_, line) =>
        canEdit ? (
          <Select<MaterialStage>
            value={line.stage}
            onChange={(value) => updateLine(line.key, { stage: value })}
            style={{ width: '100%' }}
            options={[
              { value: 'Sample', label: t('orders.materials.stages.sample') },
              { value: 'Production', label: t('orders.materials.stages.production') },
            ]}
          />
        ) : (
          <Tag>{t('orders.materials.stages.' + toCamelKey(line.stage))}</Tag>
        ),
    },
    {
      title: t('orders.materials.fields.progress'),
      key: 'progress',
      width: 160,
      render: (_, line, index) => renderProgress(line, index),
    },
    {
      title: t('orders.materials.fields.actions'),
      key: 'actions',
      width: 170,
      render: (_, line) => (
        <Space wrap size={6}>
          {renderReceiptButton(line)}
          {canEdit && (
            <Button
              danger
              type="text"
              icon={<DeleteOutlined />}
              aria-label={t('orders.materials.removeLine')}
              onClick={() => removeLine(line.key)}
            />
          )}
        </Space>
      ),
    },
  ];

  if (loading) {
    return <Spin aria-label={t('common.loading')} />;
  }

  if (error || !materials) {
    return <Alert showIcon type="error" message={error ?? t('errors.UNKNOWN')} />;
  }

  const statusTag = (
    <Tag color={materialStatusColor(materials.materialStatus)} data-testid="material-status">
      {t('orders.materialStatuses.' + toCamelKey(materials.materialStatus), {
        defaultValue: materials.materialStatus,
      })}
    </Tag>
  );

  const usageColumns: NonNullable<TableProps<MaterialUsageLineDto>['columns']> = [
    {
      title: t('orders.usage.material'),
      key: 'material',
      render: (_, line) => {
        if (line.source.toLowerCase() === 'taza' && line.itemCode) {
          const name = isAm ? (line.itemNameAm ?? line.itemNameEn) : (line.itemNameEn ?? line.itemNameAm);
          return <Typography.Text strong>{name ? `${line.itemCode} — ${name}` : line.itemCode}</Typography.Text>;
        }
        return <Typography.Text strong>{line.description}</Typography.Text>;
      },
    },
    {
      title: t('orders.usage.planned'),
      key: 'plannedQty',
      render: (_, line) => `${formatQty(line.plannedQty)} ${line.unit}`,
    },
    {
      title: t('orders.usage.issued'),
      key: 'issuedQty',
      render: (_, line) => `${formatQty(line.issuedQty)} ${line.unit}`,
    },
    {
      title: t('orders.usage.returned'),
      key: 'returnedQty',
      render: (_, line) => `${formatQty(line.returnedQty)} ${line.unit}`,
    },
    {
      title: t('orders.usage.netUsed'),
      key: 'netUsedQty',
      render: (_, line) => (
        <Typography.Text strong>{`${formatQty(line.netUsedQty)} ${line.unit}`}</Typography.Text>
      ),
    },
  ];

  const receiptNeeded = receiptTarget ? Number(receiptTarget.quantity) || 0 : 0;
  const receiptRemaining = receiptTarget ? Math.max(0, receiptNeeded - receiptTarget.receivedQty) : 0;

  const receiptFormContent = receiptTarget ? (
    <Space direction="vertical" size={12} style={{ width: '100%' }}>
      <Typography.Text strong>{lineLabel(receiptTarget)}</Typography.Text>
      <Typography.Text type="secondary">
        {t('orders.materials.receipt.remaining', {
          remaining: formatQty(receiptRemaining),
          unit: receiptTarget.unit,
        })}
      </Typography.Text>
      <div>
        <Typography.Text>{t('orders.materials.receipt.qtyReceived')}</Typography.Text>
        <Input
          inputMode="decimal"
          size="large"
          value={receiptQty}
          onChange={(e) => setReceiptQty(e.target.value)}
          data-testid="client-receipt-qty"
        />
      </div>
      <div>
        <Typography.Text>{t('orders.materials.receipt.conditionNote')}</Typography.Text>
        <Input.TextArea
          rows={2}
          value={receiptNote}
          placeholder={t('orders.materials.receipt.conditionNotePlaceholder')}
          onChange={(e) => setReceiptNote(e.target.value)}
          data-testid="client-receipt-note"
        />
      </div>
    </Space>
  ) : null;

  return (
    <Card
      title={
        <Space wrap size={8}>
          <span>{t('orders.materials.title')}</span>
          {statusTag}
        </Space>
      }
      extra={
        canEdit ? (
          <Space wrap>
            <Button
              icon={<PlusOutlined />}
              data-testid="material-add"
              size={desktop ? 'middle' : 'large'}
              onClick={addLine}
            >
              {t('orders.materials.addLine')}
            </Button>
            <Button
              type="primary"
              icon={<SaveOutlined />}
              data-testid="material-save"
              size={desktop ? 'middle' : 'large'}
              loading={saving}
              onClick={() => void handleSave()}
            >
              {t('orders.materials.save')}
            </Button>
          </Space>
        ) : undefined
      }
    >
      <Space direction="vertical" size={16} style={{ width: '100%' }}>
        {materials.isLocked && (
          <Alert showIcon type="info" message={t('orders.materials.lockedNotice')} />
        )}

        {lines.length === 0 ? (
          <Empty description={t('orders.materials.empty')} />
        ) : desktop ? (
          <div className="responsive-table">
            <Table<EditableMaterialLine>
              columns={columns}
              dataSource={lines}
              rowKey={(line) => line.key}
              pagination={false}
              onRow={() => ({ 'data-testid': 'material-line' } as Record<string, unknown>)}
            />
          </div>
        ) : (
          <Space direction="vertical" size={12} style={{ width: '100%' }}>
            {lines.map((line, index) => (
              <Card key={line.key} size="small" data-testid="material-line">
                <Space direction="vertical" size={10} style={{ width: '100%' }}>
                  {canEdit ? (
                    <>
                      <Space style={{ width: '100%', justifyContent: 'space-between' }}>
                        <Select<MaterialSource>
                          value={line.source}
                          onChange={(value) => handleSourceChange(line.key, value)}
                          style={{ width: 120 }}
                          options={[
                            { value: 'Taza', label: t('orders.materials.sources.taza') },
                            { value: 'Client', label: t('orders.materials.sources.client') },
                          ]}
                        />
                        <Select<MaterialStage>
                          value={line.stage}
                          onChange={(value) => updateLine(line.key, { stage: value })}
                          style={{ width: 130 }}
                          options={[
                            { value: 'Sample', label: t('orders.materials.stages.sample') },
                            { value: 'Production', label: t('orders.materials.stages.production') },
                          ]}
                        />
                      </Space>
                      {line.source === 'Taza' ? (
                        <Select
                          showSearch
                          optionFilterProp="label"
                          value={line.itemId ?? undefined}
                          placeholder={t('orders.materials.fields.itemPlaceholder')}
                          onChange={(value: string) => handleItemChange(line.key, value)}
                          options={itemOptions}
                          style={{ width: '100%' }}
                        />
                      ) : (
                        <Input
                          value={line.description}
                          placeholder={t('orders.materials.fields.descriptionPlaceholder')}
                          onChange={(e) => updateLine(line.key, { description: e.target.value })}
                        />
                      )}
                      <Space style={{ width: '100%' }}>
                        <Input
                          inputMode="decimal"
                          value={line.quantity}
                          placeholder={t('orders.materials.fields.quantity')}
                          onChange={(e) => updateLine(line.key, { quantity: e.target.value })}
                        />
                        <Input
                          value={line.unit}
                          placeholder={t('orders.materials.fields.unitPlaceholder')}
                          onChange={(e) => updateLine(line.key, { unit: e.target.value })}
                        />
                      </Space>
                    </>
                  ) : (
                    <>
                      <Typography.Text strong>{lineLabel(line)}</Typography.Text>
                      <Space wrap size={6}>
                        <Tag>{t('orders.materials.sources.' + toCamelKey(line.source))}</Tag>
                        <Tag>{t('orders.materials.stages.' + toCamelKey(line.stage))}</Tag>
                        <Typography.Text type="secondary">
                          {`${line.quantity} ${line.unit}`}
                        </Typography.Text>
                      </Space>
                    </>
                  )}

                  {renderProgress(line, index)}

                  <Space direction="vertical" size={8} style={{ width: '100%' }}>
                    {renderReceiptButton(line)}
                    {canEdit && (
                      <Button
                        danger
                        block
                        icon={<DeleteOutlined />}
                        onClick={() => removeLine(line.key)}
                      >
                        {t('orders.materials.removeLine')}
                      </Button>
                    )}
                  </Space>
                </Space>
              </Card>
            ))}
          </Space>
        )}

        <Card
          size="small"
          title={t('orders.usage.title')}
          data-testid="usage-panel"
        >
          {!usage || usage.lines.length === 0 ? (
            <Empty description={t('orders.usage.empty')} />
          ) : desktop ? (
            <div className="responsive-table">
              <Table<MaterialUsageLineDto>
                columns={usageColumns}
                dataSource={usage.lines}
                rowKey={(line) => line.materialRequirementId}
                pagination={false}
              />
            </div>
          ) : (
            <Space direction="vertical" size={8} style={{ width: '100%' }}>
              {usage.lines.map((line) => {
                const label =
                  line.source.toLowerCase() === 'taza' && line.itemCode
                    ? (isAm ? (line.itemNameAm ?? line.itemNameEn) : (line.itemNameEn ?? line.itemNameAm))
                      ? `${line.itemCode} — ${isAm ? (line.itemNameAm ?? line.itemNameEn) : (line.itemNameEn ?? line.itemNameAm)}`
                      : line.itemCode
                    : line.description;
                return (
                  <Card key={line.materialRequirementId} size="small">
                    <Space direction="vertical" size={4} style={{ width: '100%' }}>
                      <Typography.Text strong>{label}</Typography.Text>
                      <Typography.Text type="secondary">
                        {`${t('orders.usage.planned')}: ${formatQty(line.plannedQty)} ${line.unit}`}
                      </Typography.Text>
                      <Typography.Text type="secondary">
                        {`${t('orders.usage.issued')}: ${formatQty(line.issuedQty)} ${line.unit} · ${t('orders.usage.returned')}: ${formatQty(line.returnedQty)} ${line.unit}`}
                      </Typography.Text>
                      <Typography.Text strong>
                        {`${t('orders.usage.netUsed')}: ${formatQty(line.netUsedQty)} ${line.unit}`}
                      </Typography.Text>
                    </Space>
                  </Card>
                );
              })}
            </Space>
          )}
        </Card>
      </Space>

      <Modal
        open={receiptTarget !== null}
        title={t('orders.materials.receipt.title')}
        width={desktop ? 480 : 'calc(100vw - 24px)'}
        onCancel={closeReceiptDialog}
        footer={
          <Button
            type="primary"
            size="large"
            block
            loading={receiptSaving}
            onClick={() => void handleSubmitReceipt()}
            data-testid="client-receipt-submit"
          >
            {t('orders.materials.receipt.submit')}
          </Button>
        }
        destroyOnClose
      >
        {receiptFormContent}
      </Modal>
    </Card>
  );
}
