import {
  CameraOutlined,
  CheckCircleOutlined,
  DeleteOutlined,
  PauseCircleOutlined,
  PlayCircleOutlined,
  PlusOutlined,
  ReloadOutlined,
  UserAddOutlined,
} from '@ant-design/icons';
import {
  Alert,
  App as AntApp,
  Button,
  Card,
  Empty,
  Form,
  Input,
  Modal,
  Progress,
  Segmented,
  Select,
  Space,
  Spin,
  Tag,
  Typography,
} from 'antd';
import { useCallback, useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { StoredFile } from '../../api/contracts';
import { fetchFileBlob, uploadFile } from '../../api/files';
import { useSession } from '../../api/session';
import type { MaterialAdjustmentInput, ProductionTicketStatus, TicketDto, TicketUserDto } from '../../api/tickets';
import {
  addTicketPhotos,
  assignTicket,
  changeTicketStatus,
  completeTicket,
  listTicketOperators,
  listTickets,
  logProductionOutput,
  markSampleReady,
} from '../../api/tickets';
import { DualDate } from '../../components/DualDate';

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

function AuthenticatedImage({
  fileId,
  alt,
  thumbnail = true,
  width = 88,
  height = 88,
}: {
  fileId: string;
  alt: string;
  thumbnail?: boolean;
  width?: number;
  height?: number;
}) {
  const [src, setSrc] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    let objectUrl: string | null = null;

    fetchFileBlob(fileId, thumbnail)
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
  }, [fileId, thumbnail]);

  if (!src) {
    return null;
  }

  return (
    <img
      src={src}
      alt={alt}
      style={{
        width,
        height,
        objectFit: 'cover',
        borderRadius: 6,
        border: '1px solid #d9d9d9',
      }}
    />
  );
}

type PauseFormValues = {
  reason: string;
};

type AssignFormValues = {
  userIds: string[];
};

type FilterValue = 'all' | ProductionTicketStatus;

type AdjustmentDraftRow = {
  key: string;
  materialRequirementId: string;
  quantity: string;
};

let adjustmentRowCounter = 0;

function nextAdjustmentKey(): string {
  adjustmentRowCounter += 1;
  return `adj-${adjustmentRowCounter}`;
}

export function FloorPage() {
  const { t } = useTranslation();
  const { message } = AntApp.useApp();
  const { user } = useSession();
  const canAssign = user?.permissions.includes('tickets.assign') ?? false;
  const canUpdateOwn = user?.permissions.includes('tickets.update-own') ?? false;
  const canReportOutput = user?.permissions.includes('tickets.report-output') ?? false;
  const canComplete = user?.permissions.includes('tickets.complete') ?? false;
  const isSecondManager = user?.role === 'secondManager';

  const [statusFilter, setStatusFilter] = useState<FilterValue>('all');
  const [tickets, setTickets] = useState<TicketDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [busyTicketId, setBusyTicketId] = useState<string | null>(null);
  const [ticketErrors, setTicketErrors] = useState<Record<string, string>>({});

  const [assignModalTicket, setAssignModalTicket] = useState<TicketDto | null>(null);
  const [assignOperators, setAssignOperators] = useState<TicketUserDto[]>([]);
  const [loadingOperators, setLoadingOperators] = useState(false);
  const [assignForm] = Form.useForm<AssignFormValues>();

  const [pauseModalTicket, setPauseModalTicket] = useState<TicketDto | null>(null);
  const [pauseForm] = Form.useForm<PauseFormValues>();

  const [goodInputs, setGoodInputs] = useState<Record<string, string>>({});
  const [wasteInputs, setWasteInputs] = useState<Record<string, string>>({});
  const [sizeInputs, setSizeInputs] = useState<Record<string, Record<string, string>>>({});
  const [outputNotes, setOutputNotes] = useState<Record<string, string>>({});

  const [completeModalTicket, setCompleteModalTicket] = useState<TicketDto | null>(null);
  const [completeError, setCompleteError] = useState<string | null>(null);
  const [overrideReason, setOverrideReason] = useState('');
  const [extraRows, setExtraRows] = useState<AdjustmentDraftRow[]>([]);
  const [returnRows, setReturnRows] = useState<AdjustmentDraftRow[]>([]);

  const fileInputRefs = useRef<Record<string, HTMLInputElement | null>>({});

  const loadTickets = useCallback(async () => {
    setLoading(true);
    setLoadError(null);
    try {
      const items = await listTickets({
        floor: 'mine',
        status: statusFilter === 'all' ? undefined : statusFilter,
      });
      setTickets(items);
    } catch (failure) {
      setLoadError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setLoading(false);
    }
  }, [statusFilter, t]);

  useEffect(() => {
    void loadTickets();
  }, [loadTickets]);

  useEffect(() => {
    if (!assignModalTicket) {
      return;
    }
    let active = true;
    setLoadingOperators(true);
    listTicketOperators(assignModalTicket.floor)
      .then((items) => {
        if (active) {
          setAssignOperators(items);
        }
      })
      .catch(() => {
        if (active) {
          setAssignOperators([]);
        }
      })
      .finally(() => {
        if (active) {
          setLoadingOperators(false);
        }
      });

    assignForm.setFieldsValue({
      userIds: assignModalTicket.assignedUserIds,
    });

    return () => {
      active = false;
    };
  }, [assignModalTicket, assignForm]);

  function replaceTicket(updated: TicketDto) {
    setTickets((prev) => prev.map((item) => (item.id === updated.id ? updated : item)));
    setTicketErrors((prev) => {
      const next = { ...prev };
      delete next[updated.id];
      return next;
    });
  }

  function setTicketError(ticketId: string, errorMessage: string) {
    setTicketErrors((prev) => ({ ...prev, [ticketId]: errorMessage }));
  }

  async function handleStart(ticket: TicketDto) {
    setBusyTicketId(ticket.id);
    try {
      const updated = await changeTicketStatus(ticket.id, {
        status: 'inProgress',
        rowVersion: ticket.rowVersion,
      });
      replaceTicket(updated);
      void message.success(t('floor.messages.started'));
    } catch (failure) {
      setTicketError(ticket.id, failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setBusyTicketId(null);
    }
  }

  async function handlePauseSubmit(values: PauseFormValues) {
    if (!pauseModalTicket) {
      return;
    }
    const reason = values.reason?.trim() ?? '';
    if (!reason) {
      pauseForm.setFields([{ name: 'reason', errors: [t('errors.ORDER_REASON_REQUIRED')] }]);
      return;
    }
    setBusyTicketId(pauseModalTicket.id);
    try {
      const updated = await changeTicketStatus(pauseModalTicket.id, {
        status: 'paused',
        pauseReason: reason,
        rowVersion: pauseModalTicket.rowVersion,
      });
      replaceTicket(updated);
      setPauseModalTicket(null);
      pauseForm.resetFields();
      void message.success(t('floor.messages.paused'));
    } catch (failure) {
      setTicketError(pauseModalTicket.id, failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setBusyTicketId(null);
    }
  }

  async function handleAssignSubmit(values: AssignFormValues) {
    if (!assignModalTicket) {
      return;
    }
    setBusyTicketId(assignModalTicket.id);
    try {
      const updated = await assignTicket(assignModalTicket.id, {
        userIds: values.userIds ?? [],
        rowVersion: assignModalTicket.rowVersion,
      });
      replaceTicket(updated);
      setAssignModalTicket(null);
      assignForm.resetFields();
      void message.success(t('floor.messages.assigned'));
    } catch (failure) {
      setTicketError(assignModalTicket.id, failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setBusyTicketId(null);
    }
  }

  async function handlePhotoSelected(ticket: TicketDto, fileList: FileList | null) {
    if (!fileList || fileList.length === 0) {
      return;
    }
    const file = fileList[0];
    setBusyTicketId(ticket.id);
    try {
      const uploaded: StoredFile = await uploadFile(file);
      const updated = await addTicketPhotos(ticket.id, [uploaded.id], ticket.rowVersion);
      replaceTicket(updated);
      void message.success(t('floor.messages.photoUploaded'));
    } catch (failure) {
      setTicketError(ticket.id, failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      const input = fileInputRefs.current[ticket.id];
      if (input) {
        input.value = '';
      }
      setBusyTicketId(null);
    }
  }

  async function handleMarkReady(ticket: TicketDto) {
    setBusyTicketId(ticket.id);
    try {
      const updated = await markSampleReady(ticket.id, {
        photoFileIds: ticket.samplePhotos.map((p) => p.id),
        rowVersion: ticket.rowVersion,
      });
      replaceTicket(updated);
      void message.success(t('floor.messages.markedReady'));
    } catch (failure) {
      setTicketError(ticket.id, failure instanceof Error ? failure.message : t('errors.ORDER_SAMPLE_PHOTO_REQUIRED'));
    } finally {
      setBusyTicketId(null);
    }
  }

  async function handleLogOutput(ticket: TicketDto) {
    const hasSizeBreakdown = (ticket.sizeProgress?.length ?? 0) > 0;
    const notes = outputNotes[ticket.id]?.trim() || null;

    if (hasSizeBreakdown) {
      const entries = sizeInputs[ticket.id] ?? {};
      const parsed: Array<{ size: string; goodQty: number }> = [];
      for (const sp of ticket.sizeProgress ?? []) {
        const raw = entries[sp.size]?.trim() ?? '';
        if (!raw) continue;
        const val = Number(raw);
        if (!Number.isFinite(val) || val < 0) {
          setTicketError(ticket.id, t('floor.output.invalidNumber'));
          return;
        }
        if (val > 0) {
          parsed.push({ size: sp.size, goodQty: val });
        }
      }
      if (parsed.length === 0) {
        setTicketError(ticket.id, t('floor.output.invalidNumber'));
        return;
      }

      setBusyTicketId(ticket.id);
      try {
        let updated = ticket;
        for (const entry of parsed) {
          updated = await logProductionOutput(ticket.id, {
            goodQty: entry.goodQty,
            wasteQty: 0,
            size: entry.size,
            notes,
          });
        }
        replaceTicket(updated);
        setSizeInputs((prev) => ({ ...prev, [ticket.id]: {} }));
        setOutputNotes((prev) => ({ ...prev, [ticket.id]: '' }));
        void message.success(t('floor.messages.outputLogged'));
      } catch (failure) {
        setTicketError(ticket.id, failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
      } finally {
        setBusyTicketId(null);
      }
      return;
    }

    const rawGood = goodInputs[ticket.id]?.trim() ?? '';
    const rawWaste = wasteInputs[ticket.id]?.trim() ?? '0';
    const goodQty = rawGood === '' ? 0 : Number(rawGood);
    const wasteQty = rawWaste === '' ? 0 : Number(rawWaste);
    if (!Number.isFinite(goodQty) || goodQty < 0 || !Number.isFinite(wasteQty) || wasteQty < 0) {
      setTicketError(ticket.id, t('floor.output.invalidNumber'));
      return;
    }

    setBusyTicketId(ticket.id);
    try {
      const updated = await logProductionOutput(ticket.id, {
        goodQty,
        wasteQty,
        notes,
      });
      replaceTicket(updated);
      setGoodInputs((prev) => ({ ...prev, [ticket.id]: '' }));
      setWasteInputs((prev) => ({ ...prev, [ticket.id]: '' }));
      setOutputNotes((prev) => ({ ...prev, [ticket.id]: '' }));
      void message.success(t('floor.messages.outputLogged'));
    } catch (failure) {
      setTicketError(ticket.id, failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setBusyTicketId(null);
    }
  }

  function openCompleteModal(ticket: TicketDto) {
    setCompleteModalTicket(ticket);
    setCompleteError(null);
    setOverrideReason('');
    setExtraRows([]);
    setReturnRows([]);
  }

  function closeCompleteModal() {
    setCompleteModalTicket(null);
    setCompleteError(null);
    setOverrideReason('');
    setExtraRows([]);
    setReturnRows([]);
  }

  function parseAdjustments(rows: AdjustmentDraftRow[]): MaterialAdjustmentInput[] | null {
    const result: MaterialAdjustmentInput[] = [];
    for (const row of rows) {
      const qty = Number(row.quantity);
      if (!row.materialRequirementId || !Number.isFinite(qty) || qty <= 0) {
        return null;
      }
      result.push({
        materialRequirementId: row.materialRequirementId,
        quantity: qty,
      });
    }
    return result;
  }

  async function handleCompleteSubmit() {
    if (!completeModalTicket) {
      return;
    }
    const extraIssued = parseAdjustments(extraRows);
    const returned = parseAdjustments(returnRows);
    if (extraIssued === null || returned === null) {
      setCompleteError(t('floor.output.invalidNumber'));
      return;
    }

    setBusyTicketId(completeModalTicket.id);
    setCompleteError(null);
    try {
      const updated = await completeTicket(completeModalTicket.id, {
        reason: overrideReason.trim() || null,
        extraIssued,
        returned,
        rowVersion: completeModalTicket.rowVersion,
      });
      replaceTicket(updated);
      closeCompleteModal();
      void message.success(t('floor.messages.completed'));
    } catch (failure) {
      setCompleteError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setBusyTicketId(null);
    }
  }

  return (
    <section className="page-stack" style={{ minWidth: 0, width: '100%' }}>
      <div className="page-title users-page-heading">
        <Typography.Title level={1} style={{ margin: 0 }}>
          {t('floor.title')}
        </Typography.Title>
        <Button
          size="large"
          icon={<ReloadOutlined />}
          style={{ minHeight: 44 }}
          onClick={() => void loadTickets()}
        >
          {t('floor.actions.refresh')}
        </Button>
      </div>

      <div style={{ overflowX: 'auto', maxWidth: '100%' }}>
        <Segmented<FilterValue>
          value={statusFilter}
          onChange={(val) => setStatusFilter(val)}
          options={[
            { label: t('floor.allStatuses'), value: 'all' },
            { label: t('floor.status.queued'), value: 'queued' },
            { label: t('floor.status.inProgress'), value: 'inProgress' },
            { label: t('floor.status.paused'), value: 'paused' },
            { label: t('floor.status.ready'), value: 'ready' },
            { label: t('floor.status.completed'), value: 'completed' },
            { label: t('floor.status.closed'), value: 'closed' },
          ]}
        />
      </div>

      {loadError && <Alert showIcon type="error" message={loadError} />}

      {loading ? (
        <Spin aria-label={t('common.loading')} />
      ) : (
        <div
          data-testid="floor-queue"
          style={{
            display: 'flex',
            flexDirection: 'column',
            gap: 12,
            width: '100%',
            minWidth: 0,
          }}
        >
          {tickets.length === 0 ? (
            <Card>
              <Empty description={t('floor.empty')} />
            </Card>
          ) : (
            tickets.map((ticket) => {
              const isBusy = busyTicketId === ticket.id;
              const isTerminal = ticket.status === 'ready' || ticket.status === 'completed' || ticket.status === 'closed';
              const errorText = ticketErrors[ticket.id];

              return (
                <Card
                  key={ticket.id}
                  data-testid="ticket-card"
                  style={{ width: '100%', minWidth: 0, wordBreak: 'break-word' }}
                  styles={{ body: { padding: 14 } }}
                >
                  <Space direction="vertical" size={10} style={{ width: '100%', minWidth: 0 }}>
                    <div
                      style={{
                        display: 'flex',
                        justifyContent: 'space-between',
                        alignItems: 'flex-start',
                        flexWrap: 'wrap',
                        gap: 8,
                      }}
                    >
                      <div style={{ minWidth: 0 }}>
                        <Typography.Text strong style={{ fontSize: 16 }}>
                          {`${ticket.orderNo} — ${ticket.orderTitle}`}
                        </Typography.Text>
                        <div>
                          <Typography.Text type="secondary">
                            {`${t('floor.fields.client')}: ${ticket.clientName}`}
                          </Typography.Text>
                        </div>
                      </div>
                      <Space wrap size={4}>
                        <Tag color="blue">{t('floor.floorBadge', { floor: ticket.floor })}</Tag>
                        <Tag>{t('floor.types.' + ticket.type)}</Tag>
                        <Tag color={ticketStatusColor(ticket.status)}>
                          {t('floor.status.' + ticket.status)}
                        </Tag>
                        {ticket.revision > 0 && (
                          <Tag color="purple">
                            {t('floor.fields.revision', { revision: ticket.revision })}
                          </Tag>
                        )}
                      </Space>
                    </div>

                    <div>
                      <Typography.Text strong>{ticket.lineDescription}</Typography.Text>
                      <div>
                        <Typography.Text type="secondary">
                          {`${t('floor.fields.quantity')}: ${ticket.lineQuantity} ${ticket.lineUnit} · ${ticket.type === 'mass' ? t('floor.fields.massTarget') : t('floor.fields.targetQty')}: ${ticket.targetQty}`}
                        </Typography.Text>
                      </div>
                      {ticket.sizeBreakdown && Object.keys(ticket.sizeBreakdown).length > 0 && (
                        <Space wrap size={4} style={{ marginTop: 4 }}>
                          {Object.entries(ticket.sizeBreakdown).map(([size, qty]) => (
                            <Tag key={size}>{`${size}: ${qty}`}</Tag>
                          ))}
                        </Space>
                      )}
                    </div>

                    {ticket.type === 'mass' && (() => {
                      const goodQty = ticket.goodQty ?? 0;
                      const wasteQty = ticket.wasteQty ?? 0;
                      const percent = ticket.targetQty > 0
                        ? Math.min(100, Math.round((goodQty / ticket.targetQty) * 100))
                        : 0;
                      const sizes = ticket.sizeProgress ?? [];

                      return (
                        <div data-testid="ticket-progress" style={{ width: '100%' }}>
                          <div style={{ display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 4 }}>
                            <Typography.Text strong>
                              {`${t('floor.fields.progress')}: ${goodQty} / ${ticket.targetQty}`}
                            </Typography.Text>
                            {wasteQty > 0 && (
                              <Typography.Text type="secondary">
                                {`${t('floor.fields.waste')}: ${wasteQty}`}
                              </Typography.Text>
                            )}
                          </div>
                          <Progress
                            percent={percent}
                            status={goodQty >= ticket.targetQty ? 'success' : 'active'}
                            showInfo={false}
                          />
                          {sizes.length > 0 && (
                            <Space wrap size={6} style={{ marginTop: 6 }}>
                              {sizes.map((sp) => (
                                <Tag key={sp.size} color={sp.isComplete ? 'success' : 'default'}>
                                  {`${sp.size}: ${sp.goodQty}/${sp.targetQty}${sp.isComplete ? ` ✓` : ''}`}
                                </Tag>
                              ))}
                            </Space>
                          )}
                        </div>
                      );
                    })()}

                    <Space wrap size={12}>
                      <span>
                        <Typography.Text type="secondary">
                          {`${t('floor.fields.deadline')}: `}
                        </Typography.Text>
                        <DualDate value={ticket.deadline} showBoth={false} />
                      </span>
                      <span>
                        <Typography.Text type="secondary">
                          {`${t('floor.fields.assigned')}: `}
                        </Typography.Text>
                        <Typography.Text>
                          {ticket.assignedUsers.length > 0
                            ? ticket.assignedUsers.map((u) => u.name).join(', ')
                            : t('floor.fields.unassigned')}
                        </Typography.Text>
                      </span>
                    </Space>

                    {ticket.specifications?.description && (
                      <Typography.Text type="secondary">
                        {`${t('floor.fields.specs')}: ${ticket.specifications.description}`}
                      </Typography.Text>
                    )}

                    {ticket.notes && (
                      <Alert
                        type="info"
                        showIcon
                        message={`${t('floor.fields.notes')}: ${ticket.notes}`}
                      />
                    )}

                    {ticket.status === 'paused' && ticket.pauseReason && (
                      <Alert
                        type="warning"
                        showIcon
                        message={`${t('floor.fields.pauseReason')}: ${ticket.pauseReason}`}
                      />
                    )}

                    {errorText && (
                      <Alert type="error" showIcon message={errorText} />
                    )}

                    {ticket.approvedProofThumbnailFileId && (
                      <div>
                        <Typography.Text type="secondary" style={{ display: 'block', marginBottom: 4 }}>
                          {t('floor.fields.approvedProof')}
                        </Typography.Text>
                        <AuthenticatedImage
                          fileId={ticket.approvedProofThumbnailFileId}
                          alt={t('floor.fields.approvedProof')}
                          thumbnail
                          width={96}
                          height={96}
                        />
                      </div>
                    )}

                    {ticket.materials.length > 0 && (
                      <div>
                        <Typography.Text type="secondary" style={{ display: 'block', marginBottom: 4 }}>
                          {t('floor.fields.materials')}
                        </Typography.Text>
                        <Space direction="vertical" size={2} style={{ width: '100%' }}>
                          {ticket.materials.map((m) => (
                            <Typography.Text key={m.id}>
                              {`${m.description} — ${m.quantity} ${m.unit}`}
                            </Typography.Text>
                          ))}
                        </Space>
                      </div>
                    )}

                    {ticket.type === 'sample' && (
                      <div data-testid="sample-photos">
                        <Typography.Text type="secondary" style={{ display: 'block', marginBottom: 4 }}>
                          {t('floor.fields.samplePhotos')}
                        </Typography.Text>
                        {ticket.samplePhotos.length === 0 ? (
                          <Typography.Text type="secondary">
                            {t('floor.fields.noPhotos')}
                          </Typography.Text>
                        ) : (
                          <Space wrap size={8}>
                            {ticket.samplePhotos.map((photo) => (
                              <AuthenticatedImage
                                key={photo.id}
                                fileId={photo.id}
                                alt={photo.name}
                                thumbnail={photo.hasThumbnail}
                                width={76}
                                height={76}
                              />
                            ))}
                          </Space>
                        )}
                      </div>
                    )}

                    {ticket.type === 'mass' && !isTerminal && canReportOutput && (() => {
                      const sizes = ticket.sizeProgress ?? [];
                      const ticketSizeValues = sizeInputs[ticket.id] ?? {};

                      return (
                        <div style={{ width: '100%' }}>
                          <Typography.Text strong style={{ display: 'block', marginBottom: 6 }}>
                            {t('floor.output.title')}
                          </Typography.Text>
                          <Space direction="vertical" size={8} style={{ width: '100%' }}>
                            {sizes.length > 0 ? (
                              <div
                                style={{
                                  display: 'grid',
                                  gridTemplateColumns: 'repeat(auto-fit, minmax(110px, 1fr))',
                                  gap: 8,
                                  width: '100%',
                                }}
                              >
                                {sizes.map((sp) => (
                                  <div key={sp.size}>
                                    <Typography.Text type="secondary" style={{ display: 'block', marginBottom: 2 }}>
                                      {`${sp.size} (${sp.goodQty}/${sp.targetQty})`}
                                    </Typography.Text>
                                    <Input
                                      inputMode="numeric"
                                      size="large"
                                      placeholder="0"
                                      data-testid={`output-size-${sp.size}`}
                                      value={ticketSizeValues[sp.size] ?? ''}
                                      onChange={(e) =>
                                        setSizeInputs((prev) => ({
                                          ...prev,
                                          [ticket.id]: {
                                            ...(prev[ticket.id] ?? {}),
                                            [sp.size]: e.target.value,
                                          },
                                        }))
                                      }
                                    />
                                  </div>
                                ))}
                              </div>
                            ) : (
                              <div
                                style={{
                                  display: 'grid',
                                  gridTemplateColumns: 'repeat(2, minmax(0, 1fr))',
                                  gap: 8,
                                  width: '100%',
                                }}
                              >
                                <div>
                                  <Typography.Text type="secondary" style={{ display: 'block', marginBottom: 2 }}>
                                    {t('floor.output.good')}
                                  </Typography.Text>
                                  <Input
                                    inputMode="numeric"
                                    size="large"
                                    placeholder="0"
                                    data-testid="output-good"
                                    value={goodInputs[ticket.id] ?? ''}
                                    onChange={(e) =>
                                      setGoodInputs((prev) => ({
                                        ...prev,
                                        [ticket.id]: e.target.value,
                                      }))
                                    }
                                  />
                                </div>
                                <div>
                                  <Typography.Text type="secondary" style={{ display: 'block', marginBottom: 2 }}>
                                    {t('floor.output.waste')}
                                  </Typography.Text>
                                  <Input
                                    inputMode="numeric"
                                    size="large"
                                    placeholder="0"
                                    data-testid="output-waste"
                                    value={wasteInputs[ticket.id] ?? ''}
                                    onChange={(e) =>
                                      setWasteInputs((prev) => ({
                                        ...prev,
                                        [ticket.id]: e.target.value,
                                      }))
                                    }
                                  />
                                </div>
                              </div>
                            )}
                            <Input
                              size="large"
                              placeholder={t('floor.output.notesPlaceholder')}
                              value={outputNotes[ticket.id] ?? ''}
                              onChange={(e) =>
                                setOutputNotes((prev) => ({
                                  ...prev,
                                  [ticket.id]: e.target.value,
                                }))
                              }
                            />
                            <Button
                              type="primary"
                              size="large"
                              block
                              style={{ minHeight: 44 }}
                              data-testid="output-submit"
                              loading={isBusy}
                              onClick={() => void handleLogOutput(ticket)}
                            >
                              {t('floor.output.submit')}
                            </Button>
                          </Space>
                        </div>
                      );
                    })()}

                    <Space wrap size={8} style={{ width: '100%' }}>
                      {canAssign && !isTerminal && (
                        <Button
                          size="large"
                          icon={<UserAddOutlined />}
                          style={{ minHeight: 44 }}
                          data-testid="ticket-assign"
                          disabled={isBusy}
                          onClick={() => setAssignModalTicket(ticket)}
                        >
                          {t('floor.actions.assign')}
                        </Button>
                      )}

                      {canUpdateOwn && !isTerminal && (
                        <>
                          {(ticket.status === 'queued' || ticket.status === 'paused') && (
                            <Button
                              type="primary"
                              size="large"
                              icon={<PlayCircleOutlined />}
                              style={{ minHeight: 44 }}
                              data-testid="ticket-start"
                              loading={isBusy}
                              onClick={() => void handleStart(ticket)}
                            >
                              {t('floor.actions.start')}
                            </Button>
                          )}

                          {(ticket.status === 'inProgress' || ticket.status === 'queued') && (
                            <Button
                              size="large"
                              icon={<PauseCircleOutlined />}
                              style={{ minHeight: 44 }}
                              data-testid="ticket-pause"
                              disabled={isBusy}
                              onClick={() => {
                                pauseForm.resetFields();
                                setPauseModalTicket(ticket);
                              }}
                            >
                              {t('floor.actions.pause')}
                            </Button>
                          )}

                          {ticket.type === 'sample' && (
                            <>
                              <label style={{ display: 'inline-block' }}>
                                <input
                                  ref={(el) => {
                                    fileInputRefs.current[ticket.id] = el;
                                  }}
                                  type="file"
                                  accept="image/*"
                                  capture="environment"
                                  data-testid="sample-photo-input"
                                  style={{ display: 'none' }}
                                  onChange={(event) => void handlePhotoSelected(ticket, event.target.files)}
                                />
                                <Button
                                  size="large"
                                  icon={<CameraOutlined />}
                                  style={{ minHeight: 44 }}
                                  loading={isBusy}
                                  onClick={() => fileInputRefs.current[ticket.id]?.click()}
                                >
                                  {t('floor.actions.uploadPhoto')}
                                </Button>
                              </label>

                              <Button
                                type="primary"
                                size="large"
                                icon={<CheckCircleOutlined />}
                                style={{ minHeight: 44 }}
                                data-testid="ticket-mark-ready"
                                loading={isBusy}
                                onClick={() => void handleMarkReady(ticket)}
                              >
                                {t('floor.actions.markReady')}
                              </Button>
                            </>
                          )}
                        </>
                      )}

                      {ticket.type === 'mass' && !isTerminal && canComplete && (
                        <Button
                          type="primary"
                          size="large"
                          icon={<CheckCircleOutlined />}
                          style={{ minHeight: 44 }}
                          data-testid="ticket-complete"
                          disabled={isBusy}
                          onClick={() => openCompleteModal(ticket)}
                        >
                          {t('floor.actions.complete')}
                        </Button>
                      )}
                    </Space>
                  </Space>
                </Card>
              );
            })
          )}
        </div>
      )}

      <Modal
        open={assignModalTicket !== null}
        title={t('floor.actions.assignTitle')}
        footer={null}
        onCancel={() => {
          setAssignModalTicket(null);
          assignForm.resetFields();
        }}
        destroyOnHidden
      >
        <Form<AssignFormValues>
          form={assignForm}
          layout="vertical"
          onFinish={(values) => void handleAssignSubmit(values)}
        >
          <Form.Item name="userIds" label={t('floor.actions.selectOperators')}>
            <Select<string[]>
              mode="multiple"
              virtual={false}
              size="large"
              loading={loadingOperators}
              placeholder={t('floor.actions.selectOperatorsPlaceholder')}
              options={assignOperators.map((op) => ({
                value: op.id,
                label: op.name,
              }))}
            />
          </Form.Item>
          <Button
            type="primary"
            htmlType="submit"
            size="large"
            block
            style={{ minHeight: 44 }}
            loading={assignModalTicket !== null && busyTicketId === assignModalTicket.id}
          >
            {t('common.save')}
          </Button>
        </Form>
      </Modal>

      <Modal
        open={pauseModalTicket !== null}
        title={t('floor.actions.pauseTitle')}
        footer={null}
        onCancel={() => {
          setPauseModalTicket(null);
          pauseForm.resetFields();
        }}
        destroyOnHidden
      >
        <Form<PauseFormValues>
          form={pauseForm}
          layout="vertical"
          onFinish={(values) => void handlePauseSubmit(values)}
        >
          <div data-testid="pause-reason" style={{ marginBottom: 12 }}>
            <Space wrap size={8} style={{ marginBottom: 12 }}>
              {(['machineBreakdown', 'materialShortage', 'other'] as const).map((presetKey) => {
                const label = t('floor.actions.pausePresets.' + presetKey);
                return (
                  <Button
                    key={presetKey}
                    size="large"
                    style={{ minHeight: 44 }}
                    onClick={() => pauseForm.setFieldsValue({ reason: label })}
                  >
                    {label}
                  </Button>
                );
              })}
            </Space>
            <Form.Item
              name="reason"
              label={t('floor.actions.pauseReasonLabel')}
              rules={[{ required: true, whitespace: true, message: t('errors.ORDER_REASON_REQUIRED') }]}
            >
              <Input.TextArea
                rows={3}
                placeholder={t('floor.actions.pauseReasonPlaceholder')}
              />
            </Form.Item>
          </div>
          <Button
            type="primary"
            htmlType="submit"
            size="large"
            block
            style={{ minHeight: 44 }}
            loading={pauseModalTicket !== null && busyTicketId === pauseModalTicket.id}
          >
            {t('orders.actions.confirm')}
          </Button>
        </Form>
      </Modal>

      <Modal
        open={completeModalTicket !== null}
        title={t('floor.complete.title')}
        footer={null}
        onCancel={closeCompleteModal}
        destroyOnHidden
      >
        {completeModalTicket && (() => {
          const goodQty = completeModalTicket.goodQty ?? 0;
          const belowTarget = goodQty < completeModalTicket.targetQty;
          const tazaMaterials = completeModalTicket.materials.filter(
            (m) => m.source.toLowerCase() === 'taza',
          );
          const materialOptions = tazaMaterials.map((m) => ({
            value: m.id,
            label: `${m.description} (${m.unit})`,
          }));

          return (
            <Space direction="vertical" size={12} style={{ width: '100%' }}>
              <Typography.Text strong>
                {t('floor.complete.progressSummary', {
                  good: goodQty,
                  target: completeModalTicket.targetQty,
                })}
              </Typography.Text>

              {belowTarget && (
                <Alert
                  showIcon
                  type="warning"
                  message={t('floor.complete.belowTargetWarning', {
                    good: goodQty,
                    target: completeModalTicket.targetQty,
                  })}
                />
              )}

              {completeError && <Alert showIcon type="error" message={completeError} />}

              {belowTarget && isSecondManager && (
                <div>
                  <Typography.Text style={{ display: 'block', marginBottom: 4 }}>
                    {t('floor.complete.overrideReason')}
                  </Typography.Text>
                  <Input.TextArea
                    rows={3}
                    data-testid="override-reason"
                    placeholder={t('floor.complete.overrideReasonPlaceholder')}
                    value={overrideReason}
                    onChange={(e) => setOverrideReason(e.target.value)}
                  />
                </div>
              )}

              <div data-testid="complete-extra">
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 6 }}>
                  <Typography.Text strong>{t('floor.complete.extraTitle')}</Typography.Text>
                  <Button
                    size="small"
                    icon={<PlusOutlined />}
                    disabled={materialOptions.length === 0}
                    onClick={() =>
                      setExtraRows((prev) => [
                        ...prev,
                        {
                          key: nextAdjustmentKey(),
                          materialRequirementId: materialOptions[0]?.value ?? '',
                          quantity: '',
                        },
                      ])
                    }
                  >
                    {t('floor.complete.addLine')}
                  </Button>
                </div>
                <Space direction="vertical" size={6} style={{ width: '100%' }}>
                  {extraRows.map((row) => (
                    <Space key={row.key} style={{ width: '100%' }} wrap>
                      <Select
                        virtual={false}
                        style={{ minWidth: 160 }}
                        value={row.materialRequirementId || undefined}
                        placeholder={t('floor.complete.materialPlaceholder')}
                        options={materialOptions}
                        onChange={(value: string) =>
                          setExtraRows((prev) =>
                            prev.map((r) => (r.key === row.key ? { ...r, materialRequirementId: value } : r)),
                          )
                        }
                      />
                      <Input
                        inputMode="decimal"
                        style={{ width: 90 }}
                        placeholder={t('floor.complete.quantityPlaceholder')}
                        value={row.quantity}
                        onChange={(e) =>
                          setExtraRows((prev) =>
                            prev.map((r) => (r.key === row.key ? { ...r, quantity: e.target.value } : r)),
                          )
                        }
                      />
                      <Button
                        danger
                        type="text"
                        icon={<DeleteOutlined />}
                        aria-label={t('floor.complete.remove')}
                        onClick={() => setExtraRows((prev) => prev.filter((r) => r.key !== row.key))}
                      />
                    </Space>
                  ))}
                </Space>
              </div>

              <div data-testid="complete-return">
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 6 }}>
                  <Typography.Text strong>{t('floor.complete.returnTitle')}</Typography.Text>
                  <Button
                    size="small"
                    icon={<PlusOutlined />}
                    disabled={materialOptions.length === 0}
                    onClick={() =>
                      setReturnRows((prev) => [
                        ...prev,
                        {
                          key: nextAdjustmentKey(),
                          materialRequirementId: materialOptions[0]?.value ?? '',
                          quantity: '',
                        },
                      ])
                    }
                  >
                    {t('floor.complete.addLine')}
                  </Button>
                </div>
                <Space direction="vertical" size={6} style={{ width: '100%' }}>
                  {returnRows.map((row) => (
                    <Space key={row.key} style={{ width: '100%' }} wrap>
                      <Select
                        virtual={false}
                        style={{ minWidth: 160 }}
                        value={row.materialRequirementId || undefined}
                        placeholder={t('floor.complete.materialPlaceholder')}
                        options={materialOptions}
                        onChange={(value: string) =>
                          setReturnRows((prev) =>
                            prev.map((r) => (r.key === row.key ? { ...r, materialRequirementId: value } : r)),
                          )
                        }
                      />
                      <Input
                        inputMode="decimal"
                        style={{ width: 90 }}
                        placeholder={t('floor.complete.quantityPlaceholder')}
                        value={row.quantity}
                        onChange={(e) =>
                          setReturnRows((prev) =>
                            prev.map((r) => (r.key === row.key ? { ...r, quantity: e.target.value } : r)),
                          )
                        }
                      />
                      <Button
                        danger
                        type="text"
                        icon={<DeleteOutlined />}
                        aria-label={t('floor.complete.remove')}
                        onClick={() => setReturnRows((prev) => prev.filter((r) => r.key !== row.key))}
                      />
                    </Space>
                  ))}
                </Space>
              </div>

              <Button
                type="primary"
                size="large"
                block
                style={{ minHeight: 44 }}
                loading={busyTicketId === completeModalTicket.id}
                onClick={() => void handleCompleteSubmit()}
              >
                {t('floor.complete.confirm')}
              </Button>
            </Space>
          );
        })()}
      </Modal>
    </section>
  );
}
