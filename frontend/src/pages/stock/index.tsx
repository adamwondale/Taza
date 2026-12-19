import { CameraOutlined, CheckOutlined, CloseOutlined, PlusOutlined, SwapOutlined, WarningOutlined } from '@ant-design/icons';
import {
  Alert,
  App as AntApp,
  Button,
  Card,
  Drawer,
  Empty,
  Form,
  Input,
  Select,
  Space,
  Table,
  Tabs,
  Tag,
  Typography,
} from 'antd';
import type { TableProps } from 'antd';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { Item, Location, Supplier } from '../../api/contracts';
import { uploadFile } from '../../api/files';
import { listItems, listLocations } from '../../api/items';
import { useSession } from '../../api/session';
import {
  createDamageRequest,
  createTransfer,
  decideDamageRequest,
  listDamageRequests,
  listStockBalances,
  listStockMovements,
  listTransfers,
  receiveTransfer,
  recordStockIn,
  submitStockCount,
} from '../../api/stock';
import type {
  DamageRequest,
  StockBalance,
  StockCount,
  StockCountLine,
  StockMovement,
  StockState,
  StockTransfer,
} from '../../api/stock';
import { listSuppliers } from '../../api/suppliers';
import { DualDate } from '../../components/DualDate';
import { Money } from '../../components/Money';
import { ResponsiveList } from '../../components/ResponsiveList';
import { useMediaQuery } from '../../components/useMediaQuery';

type StockTab = 'balances' | 'damage-approvals' | 'transfers' | 'count' | 'movements';

function stateColor(state: StockState): 'success' | 'warning' | 'error' {
  if (state === 'Ok') return 'success';
  if (state === 'Low') return 'warning';
  return 'error';
}

function formatQty(value: number): string {
  return Number.isInteger(value) ? String(value) : String(Number(value.toFixed(3)));
}

function formatSignedQty(value: number): string {
  const formatted = formatQty(value);
  return value > 0 ? `+${formatted}` : formatted;
}

function parseNumeric(raw: string | undefined): number | null {
  if (!raw || raw.trim() === '') return null;
  const parsed = Number(raw.trim());
  return Number.isFinite(parsed) ? parsed : null;
}

function localizedItemName(item: { itemNameEn: string; itemNameAm: string }, language: string): string {
  return language.startsWith('am') ? item.itemNameAm : item.itemNameEn;
}

export function StockPage() {
  const { t, i18n } = useTranslation();
  const { message } = AntApp.useApp();
  const { user } = useSession();
  const isMobile = !useMediaQuery('(min-width: 768px)');
  const language = i18n.resolvedLanguage ?? 'en';

  const perms = useMemo(() => new Set(user?.permissions ?? []), [user?.permissions]);
  const canManageOwn = perms.has('stock.manage-own');
  const canRequestDamage = perms.has('stock.request-damage');
  const canApproveDamage = perms.has('stock.approve-damage');
  const canStockCount = perms.has('stock.count');
  const canViewPrices = perms.has('prices.view');
  const isManager = user?.role === 'firstManager' || user?.role === 'secondManager' || user?.role === 'systemAdmin';

  const [activeTab, setActiveTab] = useState<StockTab>('balances');
  const activeTabRef = useRef<StockTab>(activeTab);
  activeTabRef.current = activeTab;

  const [locations, setLocations] = useState<Location[]>([]);
  const [items, setItems] = useState<Item[]>([]);
  const [suppliers, setSuppliers] = useState<Supplier[]>([]);

  // Filters
  const [filterItem, setFilterItem] = useState('');
  const [filterLocation, setFilterLocation] = useState<string | undefined>(undefined);
  const [filterState, setFilterState] = useState<string | undefined>(undefined);
  const [movementLocation, setMovementLocation] = useState<string | undefined>(undefined);
  const [movementItemId, setMovementItemId] = useState<string | undefined>(undefined);
  const [movementFrom, setMovementFrom] = useState('');
  const [movementTo, setMovementTo] = useState('');

  // Data
  const [balances, setBalances] = useState<StockBalance[]>([]);
  const [damageRequests, setDamageRequests] = useState<DamageRequest[]>([]);
  const [transfers, setTransfers] = useState<StockTransfer[]>([]);
  const [movements, setMovements] = useState<StockMovement[]>([]);
  const [countResult, setCountResult] = useState<StockCount | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);

  const requestSeqRef = useRef(0);

  // Drawers
  const [stockInOpen, setStockInOpen] = useState(false);
  const [damageOpen, setDamageOpen] = useState(false);
  const [transferOpen, setTransferOpen] = useState(false);
  const [submitting, setSubmitting] = useState(false);

  // Forms
  const [stockInForm] = Form.useForm<{
    itemId: string;
    locationCode: string;
    quantity: string;
    unitCost?: string;
    supplierId?: string;
    reference?: string;
    date?: string;
  }>();
  const [damageForm] = Form.useForm<{
    itemId: string;
    locationCode: string;
    quantity: string;
    reason: string;
  }>();
  const [transferForm] = Form.useForm<{
    itemId: string;
    from: string;
    to: string;
    quantity: string;
  }>();

  // Damage photo state
  const [damagePhotoFileId, setDamagePhotoFileId] = useState<string | null>(null);
  const [damagePhotoName, setDamagePhotoName] = useState<string | null>(null);
  const [damagePhotoUploading, setDamagePhotoUploading] = useState(false);
  const [damagePhotoError, setDamagePhotoError] = useState<string | null>(null);

  // Stock count state
  const [countLocation, setCountLocation] = useState<string>('STORE_2F');
  const [countInputs, setCountInputs] = useState<Record<string, string>>({});
  const [countReasons, setCountReasons] = useState<Record<string, string>>({});

  // Allowed locations for floor roles
  const allowedLocations = useMemo(() => {
    if (isManager) return locations;
    if (user?.role === 'printLead' || user?.role === 'printOperator') {
      return locations.filter((l) => l.code === 'STORE_2F');
    }
    if (user?.role === 'garmentLead' || user?.role === 'garmentOperator') {
      return locations.filter((l) => l.code === 'STORE_6F');
    }
    return locations;
  }, [isManager, locations, user?.role]);

  // Load reference data once
  useEffect(() => {
    let active = true;
    async function loadMeta() {
      try {
        const [locs, itemsPage] = await Promise.all([
          listLocations(),
          listItems(new URLSearchParams({ pageSize: '200' })),
        ]);
        if (!active) return;
        setLocations(locs);
        setItems(itemsPage.items);
        if (perms.has('suppliers.manage')) {
          const suppliersPage = await listSuppliers(new URLSearchParams({ pageSize: '200' }));
          if (active) setSuppliers(suppliersPage.items);
        }
      } catch {
        // Non-fatal metadata load failure; main tab fetch surfaces errors.
      }
    }
    void loadMeta();
    return () => {
      active = false;
    };
  }, [perms]);

  const loadBalances = useCallback(async () => {
    const seq = ++requestSeqRef.current;
    setLoading(true);
    setError(null);
    try {
      const data = await listStockBalances({
        location: filterLocation,
        item: filterItem.trim() || undefined,
        state: filterState,
      });
      if (seq === requestSeqRef.current) setBalances(data);
    } catch (failure) {
      if (seq === requestSeqRef.current) {
        setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
      }
    } finally {
      if (seq === requestSeqRef.current) setLoading(false);
    }
  }, [filterItem, filterLocation, filterState, t]);

  const loadDamageRequests = useCallback(async () => {
    const seq = ++requestSeqRef.current;
    setLoading(true);
    setError(null);
    try {
      const data = await listDamageRequests({ status: 'Pending' });
      if (seq === requestSeqRef.current) setDamageRequests(data);
    } catch (failure) {
      if (seq === requestSeqRef.current) {
        setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
      }
    } finally {
      if (seq === requestSeqRef.current) setLoading(false);
    }
  }, [t]);

  const loadTransfers = useCallback(async () => {
    const seq = ++requestSeqRef.current;
    setLoading(true);
    setError(null);
    try {
      const data = await listTransfers();
      if (seq === requestSeqRef.current) setTransfers(data);
    } catch (failure) {
      if (seq === requestSeqRef.current) {
        setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
      }
    } finally {
      if (seq === requestSeqRef.current) setLoading(false);
    }
  }, [t]);

  const loadMovements = useCallback(async () => {
    const seq = ++requestSeqRef.current;
    setLoading(true);
    setError(null);
    try {
      const data = await listStockMovements({
        location: movementLocation,
        itemId: movementItemId,
        from: movementFrom || undefined,
        to: movementTo || undefined,
      });
      if (seq === requestSeqRef.current) setMovements(data);
    } catch (failure) {
      if (seq === requestSeqRef.current) {
        setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
      }
    } finally {
      if (seq === requestSeqRef.current) setLoading(false);
    }
  }, [movementFrom, movementItemId, movementLocation, movementTo, t]);

  const refreshCurrentTab = useCallback(async () => {
    const tab = activeTabRef.current;
    if (tab === 'balances') await loadBalances();
    else if (tab === 'damage-approvals') await loadDamageRequests();
    else if (tab === 'transfers') await loadTransfers();
    else if (tab === 'movements') await loadMovements();
    else await loadBalances();
  }, [loadBalances, loadDamageRequests, loadMovements, loadTransfers]);

  useEffect(() => {
    if (activeTab === 'balances') void loadBalances();
    else if (activeTab === 'damage-approvals') void loadDamageRequests();
    else if (activeTab === 'transfers') void loadTransfers();
    else if (activeTab === 'movements') void loadMovements();
    else void loadBalances();
  }, [activeTab, loadBalances, loadDamageRequests, loadMovements, loadTransfers]);

  const drawerCommonProps = {
    placement: isMobile ? ('bottom' as const) : ('right' as const),
    width: isMobile ? '100%' : 480,
    height: isMobile ? 'auto' : undefined,
    styles: { body: { maxHeight: '80vh', overflowY: 'auto' as const } },
  };

  async function handleStockInSubmit() {
    setError(null);
    const values = await stockInForm.validateFields();
    const qty = parseNumeric(values.quantity);
    if (qty === null || qty <= 0) {
      stockInForm.setFields([{ name: 'quantity', errors: [t('stock.messages.invalidNumber')] }]);
      return;
    }
    const cost = canViewPrices && values.unitCost ? parseNumeric(values.unitCost) : null;
    setSubmitting(true);
    try {
      await recordStockIn({
        itemId: values.itemId,
        locationCode: values.locationCode,
        quantity: qty,
        unitCost: cost,
        supplierId: values.supplierId || null,
        reference: values.reference?.trim() || null,
        date: values.date?.trim() || null,
      });
      void message.success(t('stock.messages.stockInSaved'));
      stockInForm.resetFields();
      setStockInOpen(false);
      await refreshCurrentTab();
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setSubmitting(false);
    }
  }

  async function handleDamagePhotoChange(event: React.ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    if (!file) return;
    setDamagePhotoError(null);
    setDamagePhotoUploading(true);
    try {
      const uploaded = await uploadFile(file);
      setDamagePhotoFileId(uploaded.id);
      setDamagePhotoName(uploaded.name);
    } catch (failure) {
      setDamagePhotoFileId(null);
      setDamagePhotoName(null);
      setDamagePhotoError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setDamagePhotoUploading(false);
      event.target.value = '';
    }
  }

  async function handleDamageSubmit() {
    setError(null);
    setDamagePhotoError(null);
    const values = await damageForm.validateFields();
    const qty = parseNumeric(values.quantity);
    if (qty === null || qty <= 0) {
      damageForm.setFields([{ name: 'quantity', errors: [t('stock.messages.invalidNumber')] }]);
      return;
    }
    if (!damagePhotoFileId) {
      setDamagePhotoError(t('stock.messages.photoRequired'));
      return;
    }
    setSubmitting(true);
    try {
      await createDamageRequest({
        itemId: values.itemId,
        locationCode: values.locationCode,
        quantity: qty,
        reason: values.reason.trim(),
        photoFileId: damagePhotoFileId,
      });
      void message.success(t('stock.messages.damageRequested'));
      damageForm.resetFields();
      setDamagePhotoFileId(null);
      setDamagePhotoName(null);
      setDamageOpen(false);
      await refreshCurrentTab();
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setSubmitting(false);
    }
  }

  async function handleDecideDamage(id: string, decision: 'approve' | 'reject') {
    setBusyId(id);
    setError(null);
    try {
      await decideDamageRequest(id, { decision });
      void message.success(decision === 'approve' ? t('stock.messages.damageApproved') : t('stock.messages.damageRejected'));
      await loadDamageRequests();
      void loadBalances();
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setBusyId(null);
    }
  }

  async function handleTransferSubmit() {
    setError(null);
    const values = await transferForm.validateFields();
    if (values.from === values.to) {
      transferForm.setFields([{ name: 'to', errors: [t('stock.messages.sameLocationError')] }]);
      return;
    }
    const qty = parseNumeric(values.quantity);
    if (qty === null || qty <= 0) {
      transferForm.setFields([{ name: 'quantity', errors: [t('stock.messages.invalidNumber')] }]);
      return;
    }
    setSubmitting(true);
    try {
      await createTransfer({
        itemId: values.itemId,
        from: values.from,
        to: values.to,
        quantity: qty,
      });
      void message.success(t('stock.messages.transferCreated'));
      transferForm.resetFields();
      setTransferOpen(false);
      await refreshCurrentTab();
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setSubmitting(false);
    }
  }

  async function handleReceiveTransfer(id: string) {
    setBusyId(id);
    setError(null);
    try {
      await receiveTransfer(id);
      void message.success(t('stock.messages.transferReceived'));
      await loadTransfers();
      void loadBalances();
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setBusyId(null);
    }
  }

  async function handleSubmitCount() {
    setError(null);
    const lines = balances
      .filter((b) => b.locationCode === countLocation)
      .map((b) => {
        const raw = countInputs[b.itemId];
        const parsed = parseNumeric(raw);
        if (parsed === null) return null;
        return {
          itemId: b.itemId,
          countedQty: parsed,
          reason: countReasons[b.itemId]?.trim() || null,
        };
      })
      .filter((line): line is { itemId: string; countedQty: number; reason: string | null } => line !== null);

    if (lines.length === 0) {
      setError(t('stock.messages.invalidNumber'));
      return;
    }

    setSubmitting(true);
    try {
      const result = await submitStockCount({ locationCode: countLocation, lines });
      setCountResult(result);
      void message.success(t('stock.messages.countSubmitted'));
      await loadBalances();
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setSubmitting(false);
    }
  }

  const itemOptions = useMemo(
    () =>
      items.map((item) => ({
        value: item.id,
        label: `${item.code} — ${language.startsWith('am') ? item.nameAm : item.nameEn}`,
      })),
    [items, language],
  );

  const locationOptions = useMemo(
    () =>
      locations.map((loc) => ({
        value: loc.code,
        label: `${loc.code} — ${language.startsWith('am') ? loc.nameAm : loc.nameEn}`,
      })),
    [locations, language],
  );

  const allowedLocationOptions = useMemo(
    () =>
      allowedLocations.map((loc) => ({
        value: loc.code,
        label: `${loc.code} — ${language.startsWith('am') ? loc.nameAm : loc.nameEn}`,
      })),
    [allowedLocations, language],
  );

  const balanceColumns: NonNullable<TableProps<StockBalance>['columns']> = [
    {
      title: t('stock.fields.item'),
      key: 'item',
      render: (_, row) => (
        <div className="user-name">
          <Typography.Text strong>{row.itemCode}</Typography.Text>
          <Typography.Text type="secondary">{localizedItemName(row, language)}</Typography.Text>
        </div>
      ),
    },
    {
      title: t('stock.fields.location'),
      dataIndex: 'locationCode',
      key: 'locationCode',
    },
    {
      title: t('stock.fields.onHand'),
      key: 'onHand',
      render: (_, row) => `${formatQty(row.onHand)} ${row.unit}`,
    },
    {
      title: t('stock.fields.reserved'),
      key: 'reserved',
      render: (_, row) => formatQty(row.reserved),
    },
    {
      title: t('stock.fields.available'),
      key: 'available',
      render: (_, row) => <Typography.Text strong>{formatQty(row.available)}</Typography.Text>,
    },
    {
      title: t('stock.fields.state'),
      key: 'state',
      render: (_, row) => (
        <Tag color={stateColor(row.state)} data-testid="stock-state-tag">
          {t('stock.states.' + row.state)}
        </Tag>
      ),
    },
  ];

  function renderBalanceCard(row: StockBalance) {
    return (
      <div className="user-card-content">
        <div className="user-card-heading">
          <div className="user-name">
            <Typography.Text strong>{row.itemCode}</Typography.Text>
            <Typography.Text type="secondary">{localizedItemName(row, language)}</Typography.Text>
          </div>
          <Tag color={stateColor(row.state)} data-testid="stock-state-tag">
            {t('stock.states.' + row.state)}
          </Tag>
        </div>
        <dl className="user-details">
          <dt>{t('stock.fields.location')}</dt>
          <dd>{row.locationCode}</dd>
          <dt>{t('stock.fields.onHand')}</dt>
          <dd>{`${formatQty(row.onHand)} ${row.unit}`}</dd>
          <dt>{t('stock.fields.reserved')}</dt>
          <dd>{formatQty(row.reserved)}</dd>
          <dt>{t('stock.fields.available')}</dt>
          <dd><Typography.Text strong>{formatQty(row.available)}</Typography.Text></dd>
        </dl>
      </div>
    );
  }

  const movementColumns: NonNullable<TableProps<StockMovement>['columns']> = [
    {
      title: t('stock.fields.date'),
      key: 'date',
      render: (_, m) => <DualDate value={m.movementDate ?? m.at} showBoth={false} />,
    },
    {
      title: t('stock.fields.item'),
      key: 'item',
      render: (_, m) => (
        <div className="user-name">
          <Typography.Text strong>{m.itemCode}</Typography.Text>
          <Typography.Text type="secondary">{localizedItemName(m, language)}</Typography.Text>
        </div>
      ),
    },
    {
      title: t('stock.fields.location'),
      dataIndex: 'locationCode',
      key: 'locationCode',
    },
    {
      title: t('stock.fields.type'),
      key: 'type',
      render: (_, m) => <Tag>{t('stock.movementTypes.' + m.type)}</Tag>,
    },
    {
      title: t('stock.fields.quantity'),
      key: 'quantity',
      render: (_, m) => <Typography.Text strong>{formatSignedQty(m.quantity)}</Typography.Text>,
    },
    ...(canViewPrices
      ? [{
          title: t('stock.fields.unitCost'),
          key: 'unitCost',
          render: (_: unknown, m: StockMovement) =>
            m.unitCost !== undefined && m.unitCost !== null ? <Money value={m.unitCost} /> : null,
        }]
      : []),
    {
      title: t('stock.fields.reference'),
      key: 'reference',
      render: (_, m) => m.reference ?? m.reason ?? '',
    },
  ];

  const damageColumns: NonNullable<TableProps<DamageRequest>['columns']> = [
    {
      title: t('stock.fields.item'),
      key: 'item',
      render: (_, req) => (
        <div className="user-name">
          <Typography.Text strong>{req.itemCode}</Typography.Text>
          <Typography.Text type="secondary">{localizedItemName(req, language)}</Typography.Text>
        </div>
      ),
    },
    {
      title: t('stock.fields.location'),
      dataIndex: 'locationCode',
      key: 'locationCode',
    },
    {
      title: t('stock.fields.quantity'),
      key: 'quantity',
      render: (_, req) => formatQty(req.quantity),
    },
    {
      title: t('stock.fields.reason'),
      dataIndex: 'reason',
      key: 'reason',
    },
    {
      title: t('stock.fields.requestedBy'),
      dataIndex: 'requestedByName',
      key: 'requestedByName',
    },
    ...(canApproveDamage
      ? [{
          title: t('orders.actions.title'),
          key: 'actions',
          render: (_: unknown, req: DamageRequest) => (
            <Space wrap>
              <Button
                type="primary"
                size="large"
                icon={<CheckOutlined />}
                data-testid="damage-approve"
                loading={busyId === req.id}
                onClick={() => void handleDecideDamage(req.id, 'approve')}
              >
                {t('stock.actions.approve')}
              </Button>
              <Button
                danger
                size="large"
                icon={<CloseOutlined />}
                data-testid="damage-reject"
                loading={busyId === req.id}
                onClick={() => void handleDecideDamage(req.id, 'reject')}
              >
                {t('stock.actions.reject')}
              </Button>
            </Space>
          ),
        }]
      : []),
  ];

  const transferColumns: NonNullable<TableProps<StockTransfer>['columns']> = [
    {
      title: t('stock.fields.item'),
      key: 'item',
      render: (_, tr) => (
        <div className="user-name">
          <Typography.Text strong>{tr.itemCode}</Typography.Text>
          <Typography.Text type="secondary">{localizedItemName(tr, language)}</Typography.Text>
        </div>
      ),
    },
    {
      title: t('stock.fields.fromLocation'),
      dataIndex: 'fromLocationCode',
      key: 'fromLocationCode',
    },
    {
      title: t('stock.fields.toLocation'),
      dataIndex: 'toLocationCode',
      key: 'toLocationCode',
    },
    {
      title: t('stock.fields.quantity'),
      key: 'quantity',
      render: (_, tr) => formatQty(tr.quantity),
    },
    {
      title: t('stock.fields.status'),
      key: 'status',
      render: (_, tr) => (
        <Tag color={tr.status === 'Received' ? 'success' : 'warning'}>
          {t('stock.transferStatuses.' + tr.status)}
        </Tag>
      ),
    },
    ...(canManageOwn
      ? [{
          title: t('orders.actions.title'),
          key: 'actions',
          render: (_: unknown, tr: StockTransfer) => {
            const canReceiveHere = tr.status === 'InTransit'
              && (isManager || allowedLocations.some((l) => l.code === tr.toLocationCode));
            if (!canReceiveHere) return null;
            return (
              <Button
                type="primary"
                size="large"
                icon={<CheckOutlined />}
                data-testid="transfer-receive"
                loading={busyId === tr.id}
                onClick={() => void handleReceiveTransfer(tr.id)}
              >
                {t('stock.actions.receive')}
              </Button>
            );
          },
        }]
      : []),
  ];

  const varianceColumns: NonNullable<TableProps<StockCountLine>['columns']> = [
    {
      title: t('stock.fields.item'),
      key: 'item',
      render: (_, line) => (
        <Typography.Text strong>{line.itemCode}</Typography.Text>
      ),
    },
    {
      title: t('stock.fields.systemQty'),
      key: 'systemQty',
      render: (_, line) => formatQty(line.systemQty),
    },
    {
      title: t('stock.fields.countedQty'),
      key: 'countedQty',
      render: (_, line) => formatQty(line.countedQty),
    },
    {
      title: t('stock.fields.variance'),
      key: 'variance',
      render: (_, line) => <Typography.Text strong>{formatSignedQty(line.variance)}</Typography.Text>,
    },
  ];

  const countBalances = useMemo(
    () => balances.filter((b) => b.locationCode === countLocation),
    [balances, countLocation],
  );

  const tabItems = [
    {
      key: 'balances',
      label: <span data-testid="stock-tab-balances">{t('stock.tabs.balances')}</span>,
      children: (
        <div className="page-stack">
          <div className="stock-filters">
            <Input
              allowClear
              size="large"
              placeholder={t('stock.filters.searchItem')}
              value={filterItem}
              onChange={(e) => setFilterItem(e.target.value)}
            />
            <Select
              allowClear
              size="large"
              placeholder={t('stock.filters.allLocations')}
              value={filterLocation}
              options={locationOptions}
              onChange={(v) => setFilterLocation(v)}
            />
            <Select
              allowClear
              size="large"
              placeholder={t('stock.filters.allStates')}
              value={filterState}
              options={[
                { value: 'Ok', label: t('stock.states.Ok') },
                { value: 'Low', label: t('stock.states.Low') },
                { value: 'Out', label: t('stock.states.Out') },
              ]}
              onChange={(v) => setFilterState(v)}
            />
          </div>
          <ResponsiveList
            items={balances}
            columns={balanceColumns}
            rowKey={(item) => `${item.itemId}:${item.locationId}`}
            renderCard={renderBalanceCard}
            rowTestId="stock-balance-row"
            cardTestId="stock-balance-card"
            loading={loading}
            emptyText={t('stock.messages.noBalances')}
          />
        </div>
      ),
    },
    ...(canApproveDamage
      ? [{
          key: 'damage-approvals',
          label: <span data-testid="stock-tab-damage-approvals">{t('stock.tabs.damageApprovals')}</span>,
          children: (
            <div data-testid="damage-approvals">
              <ResponsiveList
                items={damageRequests}
                columns={damageColumns}
                rowKey={(item) => item.id}
                loading={loading}
                emptyText={t('stock.messages.noDamageRequests')}
                renderCard={(req) => (
                  <div className="user-card-content">
                    <div className="user-card-heading">
                      <Typography.Text strong>{req.itemCode}</Typography.Text>
                      <Tag>{req.locationCode}</Tag>
                    </div>
                    <dl className="user-details">
                      <dt>{t('stock.fields.quantity')}</dt>
                      <dd>{formatQty(req.quantity)}</dd>
                      <dt>{t('stock.fields.reason')}</dt>
                      <dd>{req.reason}</dd>
                      <dt>{t('stock.fields.requestedBy')}</dt>
                      <dd>{req.requestedByName}</dd>
                    </dl>
                    <Space wrap>
                      <Button
                        type="primary"
                        size="large"
                        icon={<CheckOutlined />}
                        data-testid="damage-approve"
                        loading={busyId === req.id}
                        onClick={() => void handleDecideDamage(req.id, 'approve')}
                      >
                        {t('stock.actions.approve')}
                      </Button>
                      <Button
                        danger
                        size="large"
                        icon={<CloseOutlined />}
                        data-testid="damage-reject"
                        loading={busyId === req.id}
                        onClick={() => void handleDecideDamage(req.id, 'reject')}
                      >
                        {t('stock.actions.reject')}
                      </Button>
                    </Space>
                  </div>
                )}
              />
            </div>
          ),
        }]
      : []),
    {
      key: 'transfers',
      label: <span data-testid="stock-tab-transfers">{t('stock.tabs.transfers')}</span>,
      children: (
        <ResponsiveList
          items={transfers}
          columns={transferColumns}
          rowKey={(item) => item.id}
          loading={loading}
          emptyText={t('stock.messages.noTransfers')}
          renderCard={(tr) => {
            const canReceiveHere = canManageOwn
              && tr.status === 'InTransit'
              && (isManager || allowedLocations.some((l) => l.code === tr.toLocationCode));
            return (
              <div className="user-card-content">
                <div className="user-card-heading">
                  <Typography.Text strong>{tr.itemCode}</Typography.Text>
                  <Tag color={tr.status === 'Received' ? 'success' : 'warning'}>
                    {t('stock.transferStatuses.' + tr.status)}
                  </Tag>
                </div>
                <dl className="user-details">
                  <dt>{t('stock.fields.fromLocation')}</dt>
                  <dd>{tr.fromLocationCode}</dd>
                  <dt>{t('stock.fields.toLocation')}</dt>
                  <dd>{tr.toLocationCode}</dd>
                  <dt>{t('stock.fields.quantity')}</dt>
                  <dd>{formatQty(tr.quantity)}</dd>
                </dl>
                {canReceiveHere && (
                  <Button
                    type="primary"
                    size="large"
                    block
                    icon={<CheckOutlined />}
                    data-testid="transfer-receive"
                    loading={busyId === tr.id}
                    onClick={() => void handleReceiveTransfer(tr.id)}
                  >
                    {t('stock.actions.receive')}
                  </Button>
                )}
              </div>
            );
          }}
        />
      ),
    },
    ...(canStockCount
      ? [{
          key: 'count',
          label: <span data-testid="stock-tab-count">{t('stock.tabs.stockCount')}</span>,
          children: (
            <div data-testid="stock-count" className="page-stack">
              <div className="stock-filters">
                <Select
                  size="large"
                  data-testid="stock-count-location"
                  value={countLocation}
                  options={locationOptions}
                  onChange={(v) => setCountLocation(v)}
                />
              </div>
              <Card>
                {countBalances.length === 0 ? (
                  <Empty description={t('stock.messages.noBalances')} />
                ) : (
                  <div className="page-stack">
                    {countBalances.map((row) => (
                      <div key={row.itemId} className="item-location-row">
                        <div className="user-name">
                          <Typography.Text strong>{row.itemCode}</Typography.Text>
                          <Typography.Text type="secondary">
                            {`${t('stock.fields.systemQty')}: ${formatQty(row.onHand)}`}
                          </Typography.Text>
                        </div>
                        <Space wrap>
                          <Input
                            type="text"
                            inputMode="numeric"
                            size="large"
                            style={{ width: 120 }}
                            data-testid={`stock-count-input-${row.itemCode}`}
                            placeholder={t('stock.fields.countedQty')}
                            value={countInputs[row.itemId] ?? ''}
                            onChange={(e) => setCountInputs((prev) => ({ ...prev, [row.itemId]: e.target.value }))}
                          />
                          <Input
                            size="large"
                            style={{ width: 180 }}
                            placeholder={t('stock.fields.reason')}
                            value={countReasons[row.itemId] ?? ''}
                            onChange={(e) => setCountReasons((prev) => ({ ...prev, [row.itemId]: e.target.value }))}
                          />
                        </Space>
                      </div>
                    ))}
                    <Button
                      type="primary"
                      size="large"
                      className="stock-submit-btn"
                      data-testid="stock-count-submit"
                      loading={submitting}
                      onClick={() => void handleSubmitCount()}
                    >
                      {t('stock.actions.submitCount')}
                    </Button>
                  </div>
                )}
              </Card>
              {countResult && (
                <Card title={t('stock.fields.varianceReport')} data-testid="stock-count-variance-report">
                  <div className="responsive-table">
                    <Table<StockCountLine>
                      columns={varianceColumns}
                      dataSource={countResult.lines}
                      rowKey={(line) => line.id}
                      pagination={false}
                    />
                  </div>
                </Card>
              )}
            </div>
          ),
        }]
      : []),
    {
      key: 'movements',
      label: <span data-testid="stock-tab-movements">{t('stock.tabs.movements')}</span>,
      children: (
        <div data-testid="movement-history" className="page-stack">
          <div className="stock-filters">
            <Select
              allowClear
              size="large"
              placeholder={t('stock.filters.allItems')}
              value={movementItemId}
              options={itemOptions}
              onChange={(v) => setMovementItemId(v)}
            />
            <Select
              allowClear
              size="large"
              placeholder={t('stock.filters.allLocations')}
              value={movementLocation}
              options={locationOptions}
              onChange={(v) => setMovementLocation(v)}
            />
            <div className="stock-date-range">
              <Input
                type="date"
                size="large"
                aria-label={t('stock.filters.fromDate')}
                value={movementFrom}
                onChange={(e) => setMovementFrom(e.target.value)}
              />
              <Input
                type="date"
                size="large"
                aria-label={t('stock.filters.toDate')}
                value={movementTo}
                onChange={(e) => setMovementTo(e.target.value)}
              />
            </div>
          </div>
          <ResponsiveList
            items={movements}
            columns={movementColumns}
            rowKey={(item) => item.id}
            loading={loading}
            emptyText={t('stock.messages.noMovements')}
            renderCard={(m) => (
              <div className="user-card-content">
                <div className="user-card-heading">
                  <Typography.Text strong>{m.itemCode}</Typography.Text>
                  <Tag>{t('stock.movementTypes.' + m.type)}</Tag>
                </div>
                <dl className="user-details">
                  <dt>{t('stock.fields.date')}</dt>
                  <dd><DualDate value={m.movementDate ?? m.at} showBoth={false} /></dd>
                  <dt>{t('stock.fields.location')}</dt>
                  <dd>{m.locationCode}</dd>
                  <dt>{t('stock.fields.quantity')}</dt>
                  <dd><Typography.Text strong>{formatSignedQty(m.quantity)}</Typography.Text></dd>
                  {canViewPrices && m.unitCost !== undefined && m.unitCost !== null && (
                    <>
                      <dt>{t('stock.fields.unitCost')}</dt>
                      <dd><Money value={m.unitCost} /></dd>
                    </>
                  )}
                </dl>
              </div>
            )}
          />
        </div>
      ),
    },
  ];

  return (
    <section className="page-stack">
      <div className="page-title users-page-heading">
        <Typography.Title level={1}>{t('stock.title')}</Typography.Title>
        <div className="stock-actions-bar">
          {canManageOwn && (
            <Button
              type="primary"
              size="large"
              icon={<PlusOutlined />}
              data-testid="stock-in"
              onClick={() => {
                stockInForm.setFieldsValue({
                  locationCode: allowedLocations[0]?.code,
                });
                setStockInOpen(true);
              }}
            >
              {t('stock.actions.stockIn')}
            </Button>
          )}
          {canRequestDamage && (
            <Button
              size="large"
              icon={<WarningOutlined />}
              data-testid="damage-request"
              onClick={() => {
                damageForm.setFieldsValue({
                  locationCode: allowedLocations[0]?.code,
                });
                setDamagePhotoFileId(null);
                setDamagePhotoName(null);
                setDamagePhotoError(null);
                setDamageOpen(true);
              }}
            >
              {t('stock.actions.requestDamage')}
            </Button>
          )}
          {canManageOwn && (
            <Button
              size="large"
              icon={<SwapOutlined />}
              data-testid="stock-transfer"
              onClick={() => {
                transferForm.setFieldsValue({
                  from: allowedLocations[0]?.code,
                });
                setTransferOpen(true);
              }}
            >
              {t('stock.actions.transfer')}
            </Button>
          )}
        </div>
      </div>

      {error && <Alert showIcon type="error" message={error} />}

      <Tabs
        className="stock-tabs"
        activeKey={activeTab}
        onChange={(key) => setActiveTab(key as StockTab)}
        items={tabItems}
      />

      {/* Stock In Drawer */}
      <Drawer
        title={t('stock.actions.stockIn')}
        open={stockInOpen}
        onClose={() => setStockInOpen(false)}
        {...drawerCommonProps}
      >
        <div data-testid="stock-in-drawer">
          <Form form={stockInForm} layout="vertical" onFinish={() => void handleStockInSubmit()}>
            <Form.Item name="itemId" label={t('stock.fields.item')} rules={[{ required: true, message: t('common.required') }]}>
              <Select size="large" showSearch optionFilterProp="label" data-testid="stock-in-item" options={itemOptions} />
            </Form.Item>
            <Form.Item name="locationCode" label={t('stock.fields.location')} rules={[{ required: true, message: t('common.required') }]}>
              <Select size="large" data-testid="stock-in-location" options={allowedLocationOptions} />
            </Form.Item>
            <Form.Item name="quantity" label={t('stock.fields.quantity')} rules={[{ required: true, message: t('common.required') }]}>
              <Input type="text" inputMode="numeric" size="large" data-testid="stock-in-quantity" />
            </Form.Item>
            {canViewPrices && (
              <Form.Item name="unitCost" label={t('stock.fields.unitCost')}>
                <Input type="text" inputMode="numeric" size="large" data-testid="stock-in-unit-cost" />
              </Form.Item>
            )}
            {suppliers.length > 0 && (
              <Form.Item name="supplierId" label={t('stock.fields.supplier')}>
                <Select
                  allowClear
                  size="large"
                  options={suppliers.map((s) => ({ value: s.id, label: s.name }))}
                />
              </Form.Item>
            )}
            <Form.Item name="reference" label={t('stock.fields.reference')}>
              <Input size="large" data-testid="stock-in-reference" />
            </Form.Item>
            <Form.Item name="date" label={t('stock.fields.date')}>
              <Input type="date" size="large" />
            </Form.Item>
            <Button
              type="primary"
              htmlType="submit"
              size="large"
              block
              className="stock-submit-btn"
              data-testid="stock-in-submit"
              loading={submitting}
            >
              {t('stock.actions.save')}
            </Button>
          </Form>
        </div>
      </Drawer>

      {/* Damage Request Drawer */}
      <Drawer
        title={t('stock.actions.requestDamage')}
        open={damageOpen}
        onClose={() => setDamageOpen(false)}
        {...drawerCommonProps}
      >
        <div data-testid="damage-request-drawer">
          <Form form={damageForm} layout="vertical" onFinish={() => void handleDamageSubmit()}>
            <Form.Item name="itemId" label={t('stock.fields.item')} rules={[{ required: true, message: t('common.required') }]}>
              <Select size="large" showSearch optionFilterProp="label" data-testid="damage-item" options={itemOptions} />
            </Form.Item>
            <Form.Item name="locationCode" label={t('stock.fields.location')} rules={[{ required: true, message: t('common.required') }]}>
              <Select size="large" data-testid="damage-location" options={allowedLocationOptions} />
            </Form.Item>
            <Form.Item name="quantity" label={t('stock.fields.quantity')} rules={[{ required: true, message: t('common.required') }]}>
              <Input type="text" inputMode="numeric" size="large" data-testid="damage-quantity" />
            </Form.Item>
            <Form.Item name="reason" label={t('stock.fields.reason')} rules={[{ required: true, message: t('common.required') }]}>
              <Input.TextArea rows={2} data-testid="damage-reason" />
            </Form.Item>
            <Form.Item label={t('stock.fields.photo')} required>
              <Space direction="vertical" style={{ width: '100%' }}>
                <label className="ant-btn ant-btn-default ant-btn-lg" style={{ display: 'inline-flex', alignItems: 'center', gap: 8, cursor: 'pointer' }}>
                  <CameraOutlined />
                  <span>{damagePhotoUploading ? t('stock.messages.uploading') : t('stock.messages.cameraPrompt')}</span>
                  <input
                    type="file"
                    accept="image/*"
                    capture="environment"
                    data-testid="damage-photo-input"
                    className="proof-upload-input"
                    onChange={(e) => void handleDamagePhotoChange(e)}
                  />
                </label>
                {damagePhotoName && (
                  <Tag color="success" data-testid="damage-photo-status">
                    {`${t('stock.messages.photoUploaded')}: ${damagePhotoName}`}
                  </Tag>
                )}
                {damagePhotoError && <Alert showIcon type="error" message={damagePhotoError} />}
              </Space>
            </Form.Item>
            <Button
              type="primary"
              htmlType="submit"
              size="large"
              block
              className="stock-submit-btn"
              data-testid="damage-submit"
              loading={submitting || damagePhotoUploading}
            >
              {t('stock.actions.save')}
            </Button>
          </Form>
        </div>
      </Drawer>

      {/* Transfer Drawer */}
      <Drawer
        title={t('stock.actions.transfer')}
        open={transferOpen}
        onClose={() => setTransferOpen(false)}
        {...drawerCommonProps}
      >
        <div data-testid="stock-transfer-drawer">
          <Form form={transferForm} layout="vertical" onFinish={() => void handleTransferSubmit()}>
            <Form.Item name="itemId" label={t('stock.fields.item')} rules={[{ required: true, message: t('common.required') }]}>
              <Select size="large" showSearch optionFilterProp="label" data-testid="transfer-item" options={itemOptions} />
            </Form.Item>
            <Form.Item name="from" label={t('stock.fields.fromLocation')} rules={[{ required: true, message: t('common.required') }]}>
              <Select size="large" data-testid="transfer-from" options={allowedLocationOptions} />
            </Form.Item>
            <Form.Item name="to" label={t('stock.fields.toLocation')} rules={[{ required: true, message: t('common.required') }]}>
              <Select size="large" data-testid="transfer-to" options={locationOptions} />
            </Form.Item>
            <Form.Item name="quantity" label={t('stock.fields.quantity')} rules={[{ required: true, message: t('common.required') }]}>
              <Input type="text" inputMode="numeric" size="large" data-testid="transfer-quantity" />
            </Form.Item>
            <Button
              type="primary"
              htmlType="submit"
              size="large"
              block
              className="stock-submit-btn"
              data-testid="transfer-submit"
              loading={submitting}
            >
              {t('stock.actions.save')}
            </Button>
          </Form>
        </div>
      </Drawer>
    </section>
  );
}
