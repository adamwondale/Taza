import { useInvalidate } from '@refinedev/core';
import { Alert, App as AntApp, Button, Drawer, Form, Input, Modal, Space, Typography } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { OrderDetail } from '../api/contracts';
import { ApiError } from '../api/errors';
import { runOrderAction } from '../api/orders';
import { useMediaQuery } from './useMediaQuery';

type ReasonValues = {
  reason: string;
};

const reasonRequiredActions = new Set(['hold', 'cancel']);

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
  const desktop = useMediaQuery('(min-width: 768px)');
  const [form] = Form.useForm<ReasonValues>();
  const [pendingAction, setPendingAction] = useState<string | null>(null);
  const [loadingAction, setLoadingAction] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  async function executeAction(action: string, reason?: string) {
    setLoadingAction(action);
    setError(null);
    try {
      await runOrderAction(order.id, action, {
        reason: reason ?? null,
        rowVersion: order.rowVersion,
      });
      setPendingAction(null);
      form.resetFields();
      void message.success(t('orders.actionSuccess'));
      await invalidate({
        resource: 'orders',
        invalidates: ['list', 'detail'],
        id: order.id,
      });
      onCompleted();
    } catch (failure) {
      if (failure instanceof ApiError && failure.code === 'ORDER_REASON_REQUIRED' && pendingAction) {
        form.setFields([{ name: 'reason', errors: [failure.message] }]);
      } else {
        setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
      }
    } finally {
      setLoadingAction(null);
    }
  }

  function handleActionClick(action: string) {
    setError(null);
    if (reasonRequiredActions.has(action)) {
      form.resetFields();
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
    form.resetFields();
    setError(null);
  }

  const dialogForm = (
    <Form<ReasonValues>
      form={form}
      layout="vertical"
      onFinish={(values) => {
        if (pendingAction) {
          void executeAction(pendingAction, values.reason.trim());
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

  if (order.allowedActions.length === 0 && order.blockedActions.length === 0) {
    return null;
  }

  return (
    <div className="order-allowed-actions">
      {error && !pendingAction && <Alert className="form-notice" showIcon type="error" message={error} />}
      <Space wrap align="start">
        {order.allowedActions.map((action) => (
          <Button
            key={action}
            size="large"
            type={action === 'resume' ? 'primary' : 'default'}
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

      {desktop ? (
        <Modal
          open={pendingAction !== null}
          title={pendingAction ? t('orders.actions.' + pendingAction, { defaultValue: pendingAction }) : ''}
          footer={null}
          onCancel={closeDialog}
          destroyOnHidden
        >
          {dialogForm}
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
          {dialogForm}
        </Drawer>
      )}
    </div>
  );
}
