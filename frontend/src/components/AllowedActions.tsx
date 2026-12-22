import { DownloadOutlined } from '@ant-design/icons';
import { useInvalidate } from '@refinedev/core';
import { Alert, App as AntApp, Button, Drawer, Form, Input, Modal, Radio, Select, Space, Spin, Tag, Typography } from 'antd';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { clientDecisions, designRejectOutcomes, shareChannels } from '../api/contracts';
import type {
  ClientDecision,
  DesignRejectOutcome,
  OrderActionRequest,
  OrderDetail,
  ShareChannel,
  StoredFile,
  User,
} from '../api/contracts';
import { ApiError } from '../api/errors';
import { downloadFile } from '../api/files';
import { getAuthorizationPreview } from '../api/materials';
import type { AuthorizationPreviewDto } from '../api/materials';
import { runOrderAction } from '../api/orders';
import { useSession } from '../api/session';
import { listUsers } from '../api/users';
import type { SampleChangeScope } from '../api/tickets';
import { ProofUploadPanel } from './ProofUploadPanel';
import { useMediaQuery } from './useMediaQuery';

type ReasonValues = {
  reason: string;
};

type StartDesignValues = {
  designerId?: string;
};

type ShareProofValues = {
  channel: ShareChannel;
};

type LogDecisionValues = {
  decision: ClientDecision;
  scope?: SampleChangeScope;
  lineIds?: string[];
  clientContact?: string;
  notes?: string;
  outcome?: DesignRejectOutcome;
};

const modalActions = new Set([
  'hold',
  'cancel',
  'skip-sample',
  'start-design',
  'upload-proof',
  'mark-proof-shared',
  'log-design-decision',
  'log-sample-decision',
  'authorize-mass-production',
]);

const forceModalActions = new Set([
  'skip-sample',
  'log-sample-decision',
  'authorize-mass-production',
]);

export function AllowedActions({
  order,
  onCompleted,
}: {
  order: OrderDetail;
  onCompleted: () => void;
}) {
  const { t } = useTranslation();
  const { message } = AntApp.useApp();
  const invalidate = useInvalidate();
  const { user } = useSession();
  const desktop = useMediaQuery('(min-width: 768px)');
  const [reasonForm] = Form.useForm<ReasonValues>();
  const [startDesignForm] = Form.useForm<StartDesignValues>();
  const [shareForm] = Form.useForm<ShareProofValues>();
  const [decisionForm] = Form.useForm<LogDecisionValues>();

  const [pendingAction, setPendingAction] = useState<string | null>(null);
  const [loadingAction, setLoadingAction] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const [designers, setDesigners] = useState<User[]>([]);
  const [loadingDesigners, setLoadingDesigners] = useState(false);
  const [proofFiles, setProofFiles] = useState<StoredFile[]>([]);
  const [evidenceFiles, setEvidenceFiles] = useState<StoredFile[]>([]);
  const [authPreview, setAuthPreview] = useState<AuthorizationPreviewDto | null>(null);
  const [loadingPreview, setLoadingPreview] = useState(false);

  const watchedDecision = Form.useWatch('decision', decisionForm);
  const watchedScope = Form.useWatch('scope', decisionForm);
  const watchedOutcome = Form.useWatch('outcome', decisionForm);
  const productionLines = order.lines.filter((l) => l.kind === 'print' || l.kind === 'garment');
  const canCancel = user?.permissions.includes('orders.cancel') ?? false;
  const availableOutcomes = canCancel
    ? designRejectOutcomes
    : designRejectOutcomes.filter((outcome) => outcome !== 'cancel');

  useEffect(() => {
    if (pendingAction !== 'start-design') {
      return;
    }

    let active = true;
    setLoadingDesigners(true);
    listUsers(new URLSearchParams({ role: 'Designer', isActive: 'true', pageSize: '100' }))
      .then((page) => {
        if (active) {
          setDesigners(page.items);
        }
      })
      .catch(() => {
        if (active) {
          setDesigners([]);
        }
      })
      .finally(() => {
        if (active) {
          setLoadingDesigners(false);
        }
      });

    return () => {
      active = false;
    };
  }, [pendingAction]);

  useEffect(() => {
    if (pendingAction !== 'authorize-mass-production') {
      return;
    }

    let active = true;
    setLoadingPreview(true);
    setAuthPreview(null);
    getAuthorizationPreview(order.id)
      .then((preview) => {
        if (active) {
          setAuthPreview(preview);
        }
      })
      .catch((failure: unknown) => {
        if (active) {
          setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
        }
      })
      .finally(() => {
        if (active) {
          setLoadingPreview(false);
        }
      });

    return () => {
      active = false;
    };
  }, [pendingAction, order.id, t]);

  function resetAllForms() {
    reasonForm.resetFields();
    startDesignForm.resetFields();
    shareForm.resetFields();
    decisionForm.resetFields();
    setProofFiles([]);
    setEvidenceFiles([]);
    setAuthPreview(null);
  }

  async function executeAction(action: string, payload?: OrderActionRequest) {
    setLoadingAction(action);
    setError(null);
    try {
      await runOrderAction(order.id, action, {
        ...payload,
        rowVersion: order.rowVersion,
      });
      setPendingAction(null);
      resetAllForms();
      void message.success(t('orders.actionSuccess'));
      await invalidate({
        resource: 'orders',
        invalidates: ['list', 'detail'],
        id: order.id,
      });
      onCompleted();
    } catch (failure) {
      if (failure instanceof ApiError && failure.code === 'ORDER_REASON_REQUIRED' && pendingAction) {
        reasonForm.setFields([{ name: 'reason', errors: [failure.message] }]);
      } else if (
        failure instanceof ApiError
        && failure.code === 'ORDER_NOTES_REQUIRED'
        && (pendingAction === 'log-design-decision' || pendingAction === 'log-sample-decision')
      ) {
        decisionForm.setFields([{ name: 'notes', errors: [failure.message] }]);
      } else {
        setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
      }
    } finally {
      setLoadingAction(null);
    }
  }

  function handleActionClick(action: string) {
    setError(null);
    if (modalActions.has(action)) {
      resetAllForms();
      if (action === 'log-sample-decision') {
        decisionForm.setFieldsValue({
          scope: 'sample',
          lineIds: productionLines.map((l) => l.id),
        });
      }
      setPendingAction(action);
      return;
    }
    void executeAction(action);
  }

  function closeDialog() {
    if (loadingAction) {
      return;
    }
    setPendingAction(null);
    resetAllForms();
    setError(null);
  }

  const latestProof = order.proofs.length > 0
    ? [...order.proofs].sort((a, b) => b.version - a.version)[0]
    : null;

  function renderDialogContent() {
    if (pendingAction === 'hold' || pendingAction === 'cancel' || pendingAction === 'skip-sample') {
      return (
        <Form<ReasonValues>
          form={reasonForm}
          layout="vertical"
          onFinish={(values) => {
            if (pendingAction) {
              void executeAction(pendingAction, { reason: values.reason.trim() });
            }
          }}
        >
          {error && <Alert className="form-notice" showIcon type="error" message={error} />}
          <Form.Item
            name="reason"
            label={t('orders.actions.reasonLabel')}
            rules={[{ required: true, whitespace: true, message: t('errors.ORDER_REASON_REQUIRED') }]}
          >
            <Input.TextArea
              data-testid="reason-input"
              rows={3}
              placeholder={t('orders.actions.reasonPlaceholder')}
            />
          </Form.Item>
          <Button
            type="primary"
            htmlType="submit"
            size="large"
            block={!desktop}
            danger={pendingAction === 'cancel'}
            loading={loadingAction !== null && loadingAction === pendingAction}
            data-testid="reason-confirm"
          >
            {t('orders.actions.confirm')}
          </Button>
        </Form>
      );
    }

    if (pendingAction === 'start-design') {
      return (
        <Form<StartDesignValues>
          form={startDesignForm}
          layout="vertical"
          onFinish={(values) => {
            void executeAction('start-design', {
              designerId: values.designerId ?? null,
            });
          }}
        >
          {error && <Alert className="form-notice" showIcon type="error" message={error} />}
          <Form.Item name="designerId" label={t('orders.actions.assignDesigner')}>
            <Select<string>
              allowClear
              virtual={false}
              size="large"
              loading={loadingDesigners}
              data-testid="start-design-designer"
              placeholder={t('orders.actions.unassignedOption')}
              options={designers.map((designer) => ({
                value: designer.id,
                label: `${designer.name} (${designer.userName})`,
              }))}
            />
          </Form.Item>
          <Button
            type="primary"
            htmlType="submit"
            size="large"
            block={!desktop}
            loading={loadingAction === 'start-design'}
            data-testid="start-design-confirm"
          >
            {t('orders.actions.confirm')}
          </Button>
        </Form>
      );
    }

    if (pendingAction === 'upload-proof') {
      return (
        <div className="page-stack">
          {error && <Alert showIcon type="error" message={error} />}
          <ProofUploadPanel
            value={proofFiles}
            onChange={(files) => {
              setProofFiles(files);
              if (files.length > 0) {
                setError(null);
              }
            }}
            inputTestId="proof-upload"
            listTestId="proof-upload-list"
          />
          <Button
            type="primary"
            size="large"
            block={!desktop}
            loading={loadingAction === 'upload-proof'}
            data-testid="upload-proof-confirm"
            onClick={() => {
              if (proofFiles.length === 0) {
                setError(t('errors.ORDER_PROOF_FILE_REQUIRED'));
                return;
              }
              void executeAction('upload-proof', {
                fileIds: proofFiles.map((file) => file.id),
              });
            }}
          >
            {t('orders.actions.confirm')}
          </Button>
        </div>
      );
    }

    if (pendingAction === 'mark-proof-shared') {
      return (
        <Form<ShareProofValues>
          form={shareForm}
          layout="vertical"
          onFinish={(values) => {
            void executeAction('mark-proof-shared', {
              channel: values.channel,
            });
          }}
        >
          {error && <Alert className="form-notice" showIcon type="error" message={error} />}
          {latestProof && latestProof.files.length > 0 && (
            <div className="form-notice">
              <Space wrap>
                {latestProof.files.map((file) => (
                  <Button
                    key={file.id}
                    size="large"
                    icon={<DownloadOutlined />}
                    onClick={() => void downloadFile(file.id, file.name)}
                  >
                    {`${t('orders.actions.downloadLatestProof')}: ${file.name}`}
                  </Button>
                ))}
              </Space>
            </div>
          )}
          <Form.Item
            name="channel"
            label={t('orders.actions.shareChannel')}
            rules={[{ required: true, message: t('common.required') }]}
          >
            <Select<ShareChannel>
              virtual={false}
              size="large"
              data-testid="share-channel"
              options={shareChannels.map((channel) => ({
                value: channel,
                label: t('orders.shareChannels.' + channel),
              }))}
            />
          </Form.Item>
          <Button
            type="primary"
            htmlType="submit"
            size="large"
            block={!desktop}
            loading={loadingAction === 'mark-proof-shared'}
            data-testid="share-proof-confirm"
          >
            {t('orders.actions.confirm')}
          </Button>
        </Form>
      );
    }

    if (pendingAction === 'log-design-decision' || pendingAction === 'log-sample-decision') {
      const isSampleDecision = pendingAction === 'log-sample-decision';
      const notesRequired = watchedDecision === 'changesRequested' || watchedDecision === 'rejected';
      return (
        <Form<LogDecisionValues>
          form={decisionForm}
          layout="vertical"
          onFinish={(values) => {
            const notes = values.notes?.trim() || null;
            const scope = isSampleDecision && values.decision === 'changesRequested'
              ? (values.scope ?? 'sample')
              : null;
            const lineIds = isSampleDecision && values.decision === 'changesRequested' && scope === 'sample'
              ? (values.lineIds && values.lineIds.length > 0 ? values.lineIds : productionLines.map((l) => l.id))
              : null;
            void executeAction(pendingAction, {
              decision: values.decision,
              ...(isSampleDecision ? { scope, lineIds } : {}),
              clientContact: values.clientContact?.trim() || null,
              notes,
              reason: values.decision === 'rejected' ? notes : null,
              outcome: values.decision === 'rejected' ? values.outcome ?? null : null,
              evidenceFileId: evidenceFiles[0]?.id ?? null,
            });
          }}
        >
          {error && <Alert className="form-notice" showIcon type="error" message={error} />}
          <Form.Item
            name="decision"
            label={t('orders.actions.decision')}
            rules={[{ required: true, message: t('common.required') }]}
          >
            <Select<ClientDecision>
              virtual={false}
              size="large"
              data-testid="decision-select"
              options={clientDecisions.map((decision) => ({
                value: decision,
                label: t('orders.decisions.' + decision),
              }))}
            />
          </Form.Item>
          {isSampleDecision && watchedDecision === 'changesRequested' && (
            <>
              <Form.Item
                name="scope"
                label={t('orders.actions.scope')}
                rules={[{ required: true, message: t('common.required') }]}
              >
                <Radio.Group data-testid="decision-scope">
                  <Space direction="vertical" size={6}>
                    <Radio value="sample">{t('orders.actions.scopeSample')}</Radio>
                    <Radio value="design">{t('orders.actions.scopeDesign')}</Radio>
                  </Space>
                </Radio.Group>
              </Form.Item>
              {(watchedScope ?? 'sample') === 'sample' && productionLines.length > 0 && (
                <Form.Item
                  name="lineIds"
                  label={t('orders.actions.lines')}
                  extra={t('orders.actions.linesAllHint')}
                >
                  <Select<string[]>
                    mode="multiple"
                    virtual={false}
                    size="large"
                    options={productionLines.map((line) => ({
                      value: line.id,
                      label: `${line.description} (${line.quantity} ${line.unit})`,
                    }))}
                  />
                </Form.Item>
              )}
            </>
          )}
          <Form.Item name="clientContact" label={t('orders.actions.clientContact')}>
            <Input
              data-testid="decision-contact"
              size="large"
              maxLength={256}
              placeholder={t('orders.actions.clientContactPlaceholder')}
            />
          </Form.Item>
          {watchedDecision === 'rejected' && (
            <Form.Item
              name="outcome"
              label={t('orders.actions.outcome')}
              rules={[{ required: true, message: t('common.required') }]}
            >
              <Select<DesignRejectOutcome>
                virtual={false}
                size="large"
                data-testid="decision-outcome"
                options={availableOutcomes.map((outcome) => ({
                  value: outcome,
                  label: t('orders.rejectOutcomes.' + outcome),
                }))}
              />
            </Form.Item>
          )}
          <Form.Item
            name="notes"
            label={t('orders.actions.notes')}
            rules={
              notesRequired
                ? [{ required: true, whitespace: true, message: t('errors.ORDER_NOTES_REQUIRED') }]
                : undefined
            }
          >
            <Input.TextArea
              data-testid="decision-notes"
              rows={3}
              placeholder={t('orders.actions.notesPlaceholder')}
            />
          </Form.Item>
          <Form.Item label={t('orders.actions.evidence')}>
            <ProofUploadPanel
              value={evidenceFiles}
              onChange={setEvidenceFiles}
              multiple={false}
              inputTestId="decision-evidence"
              listTestId="decision-evidence-list"
            />
          </Form.Item>
          <Button
            type="primary"
            htmlType="submit"
            size="large"
            block={!desktop}
            danger={watchedDecision === 'rejected' && watchedOutcome === 'cancel'}
            loading={loadingAction === pendingAction}
            data-testid="decision-confirm"
          >
            {t('orders.actions.confirm')}
          </Button>
        </Form>
      );
    }

    if (pendingAction === 'authorize-mass-production') {
      return (
        <div className="page-stack">
          {error && <Alert showIcon type="error" message={error} />}
          <div data-testid="authorize-preview">
            {loadingPreview && <Spin aria-label={t('orders.authorize.loading')} />}
            {!loadingPreview && authPreview && (
              <Space direction="vertical" size={12} style={{ width: '100%' }}>
                {authPreview.blockingCodes.length > 0 && (
                  <Alert
                    showIcon
                    type="error"
                    message={t('orders.authorize.blockingTitle')}
                    description={
                      <Space direction="vertical" size={4}>
                        {authPreview.blockingCodes.map((code) => (
                          <span key={code}>{t('errors.' + code, { defaultValue: code })}</span>
                        ))}
                      </Space>
                    }
                  />
                )}
                <div>
                  <Typography.Text strong style={{ display: 'block', marginBottom: 4 }}>
                    {t('orders.authorize.stockDeductions')}
                  </Typography.Text>
                  {authPreview.materialLines.length === 0 ? (
                    <Typography.Text type="secondary">
                      {t('orders.authorize.noDeductions')}
                    </Typography.Text>
                  ) : (
                    <Space direction="vertical" size={4} style={{ width: '100%' }}>
                      {authPreview.materialLines.map((line) => (
                        <Typography.Text key={line.materialRequirementId}>
                          {`${line.itemCode} −${line.quantityToDeduct} ${line.unit}`}
                        </Typography.Text>
                      ))}
                    </Space>
                  )}
                </div>
                {authPreview.ticketsToCreate.length > 0 && (
                  <div>
                    <Typography.Text strong style={{ display: 'block', marginBottom: 4 }}>
                      {t('orders.authorize.ticketsToCreate')}
                    </Typography.Text>
                    <Space direction="vertical" size={4} style={{ width: '100%' }}>
                      {authPreview.ticketsToCreate.map((ticket) => (
                        <div key={ticket.orderLineId}>
                          <Typography.Text>{ticket.description} </Typography.Text>
                          <Tag color="blue">
                            {t('orders.authorize.floorTarget', {
                              floor: ticket.floor,
                              target: ticket.targetQty,
                              unit: ticket.unit,
                            })}
                          </Tag>
                        </div>
                      ))}
                    </Space>
                  </div>
                )}
              </Space>
            )}
          </div>
          <Button
            type="primary"
            size="large"
            block={!desktop}
            style={{ minHeight: 44 }}
            disabled={loadingPreview || (authPreview !== null && !authPreview.canAuthorize)}
            loading={loadingAction === 'authorize-mass-production'}
            data-testid="authorize-confirm"
            onClick={() => void executeAction('authorize-mass-production')}
          >
            {t('orders.authorize.confirm')}
          </Button>
        </div>
      );
    }

    return null;
  }

  const visibleAllowedActions = order.status === 'awaitingSampleApproval'
    ? order.allowedActions.filter((a) => a !== 'authorize-mass-production')
    : order.allowedActions;

  if (visibleAllowedActions.length === 0 && order.blockedActions.length === 0) {
    return null;
  }

  return (
    <div className="order-allowed-actions">
      {error && !pendingAction && <Alert className="form-notice" showIcon type="error" message={error} />}
      <Space wrap align="start">
        {visibleAllowedActions.map((action) => (
          <Button
            key={action}
            size="large"
            type={
              action === 'resume'
              || action === 'start-design'
              || action === 'upload-proof'
              || action === 'mark-proof-shared'
              || action === 'log-design-decision'
              || action === 'mark-sample-presented'
              || action === 'log-sample-decision'
              || action === 'authorize-mass-production'
                ? 'primary'
                : 'default'
            }
            danger={action === 'cancel'}
            loading={loadingAction === action}
            data-testid={`action-${action}`}
            onClick={() => handleActionClick(action)}
          >
            {t('orders.actions.' + action, { defaultValue: action })}
          </Button>
        ))}
        {order.blockedActions.map((blocked) => (
          <div key={blocked.action} className="order-blocked-action">
            <Button
              disabled
              size="large"
              data-testid={`action-${blocked.action}`}
            >
              {t('orders.actions.' + blocked.action, { defaultValue: blocked.action })}
            </Button>
            <Typography.Text type="secondary" data-testid="action-blocked-reason">
              {t('errors.' + blocked.code, { defaultValue: t('errors.UNKNOWN') })}
            </Typography.Text>
          </div>
        ))}
      </Space>

      {desktop || (pendingAction !== null && forceModalActions.has(pendingAction)) ? (
        <Modal
          open={pendingAction !== null}
          title={pendingAction ? t('orders.actions.' + pendingAction, { defaultValue: pendingAction }) : ''}
          footer={null}
          onCancel={closeDialog}
          destroyOnHidden
        >
          {renderDialogContent()}
        </Modal>
      ) : (
        <Drawer
          open={pendingAction !== null}
          placement="bottom"
          height="auto"
          title={pendingAction ? t('orders.actions.' + pendingAction, { defaultValue: pendingAction }) : ''}
          onClose={closeDialog}
          destroyOnHidden
        >
          {renderDialogContent()}
        </Drawer>
      )}
    </div>
  );
}
