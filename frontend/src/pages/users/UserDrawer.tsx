import { App, Alert, Button, Drawer, Form, Input, Select, Space } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { roles } from '../../api/contracts';
import type { CreateUser, Role, User } from '../../api/contracts';
import { createUser, deactivateUser, resetUserPassword, updateUser } from '../../api/users';
import { useMediaQuery } from '../../components/useMediaQuery';

export type UserAction =
  | { type: 'create' }
  | { type: 'edit' | 'deactivate' | 'reset'; target: User };

type UserFields = CreateUser & { isActive?: boolean };

const floors = [1, 2, 6].map((floor) => ({ value: floor, label: String(floor) }));
const titles = {
  create: 'users.create',
  edit: 'users.edit',
  deactivate: 'users.deactivate',
  reset: 'users.resetPassword',
} as const;

export function UserDrawer({ action, close, onSaved }: { action: UserAction; close: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const { message } = App.useApp();
  const desktop = useMediaQuery('(min-width: 768px)');
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);
  const target = action.type === 'create' ? undefined : action.target;
  const required = { required: true, message: t('common.required') };
  const passwordRules = [required, { min: 8, message: t('common.minPassword', { count: 8 }) }];

  async function submit(operation: () => Promise<unknown>, successKey: string) {
    setPending(true);
    setError(undefined);
    try {
      await operation();
      onSaved();
      close();
      void message.success(t(successKey));
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setPending(false);
    }
  }

  async function save(values: UserFields) {
    const body = {
      name: values.name.trim(),
      role: values.role,
      floor: values.floor,
      phone: values.phone?.trim() ?? '',
    };

    if (target) {
      await submit(() => updateUser(target.id, { ...body, isActive: values.isActive }), 'users.saved');
    } else {
      await submit(() => createUser({
        ...body,
        userName: values.userName.trim(),
        password: values.password,
      }), 'users.saved');
    }
  }

  return (
    <Drawer
      title={t(titles[action.type])}
      open
      placement={desktop ? 'right' : 'bottom'}
      width={desktop ? 500 : undefined}
      height={desktop ? undefined : 'min(88dvh, 720px)'}
      onClose={pending ? undefined : close}
      maskClosable={!pending}
      keyboard={!pending}
      closable={!pending}
    >
      {error && <Alert className="form-notice" showIcon type="error" message={error} />}
      {action.type === 'deactivate' ? (
        <>
          <p>{t('users.confirmDeactivate', { userName: action.target.userName })}</p>
          <Space wrap>
            <Button size="large" onClick={close} disabled={pending}>{t('common.cancel')}</Button>
            <Button
              data-testid="user-deactivate-confirm"
              danger
              type="primary"
              size="large"
              loading={pending}
              onClick={() => void submit(() => deactivateUser(action.target.id), 'users.deactivated')}
            >
              {t('users.deactivate')}
            </Button>
          </Space>
        </>
      ) : action.type === 'reset' ? (
        <Form<{ newPassword: string }>
          layout="vertical"
          onFinish={({ newPassword }) => void submit(
            () => resetUserPassword(action.target.id, newPassword), 'users.passwordReset',
          )}
        >
          <Form.Item name="newPassword" label={t('users.newPassword')} rules={passwordRules}>
            <Input.Password data-testid="user-reset-new-password" size="large" autoComplete="new-password" />
          </Form.Item>
          <Button data-testid="user-reset-password-confirm" type="primary" htmlType="submit" size="large" loading={pending}>
            {t('common.save')}
          </Button>
        </Form>
      ) : (
        <Form<UserFields> layout="vertical" initialValues={target ?? { floor: 1 }} onFinish={(values) => void save(values)}>
          <div className="user-form-grid">
            <Form.Item name="name" label={t('users.name')} rules={[required]}>
              <Input data-testid="users-form-name" size="large" autoComplete="name" />
            </Form.Item>
            <Form.Item name="userName" label={t('users.username')} rules={[required]}>
              <Input data-testid="users-form-username" size="large" disabled={!!target} autoComplete="username" autoCapitalize="none" />
            </Form.Item>
            <Form.Item name="role" label={t('users.role')} rules={[required]}>
              <Select<Role>
                data-testid="users-form-role"
                size="large"
                virtual={false}
                options={roles.map((value) => ({ value, label: t('roles.' + value) }))}
              />
            </Form.Item>
            <Form.Item name="floor" label={t('users.floor')} rules={[required]}>
              <Select<number> data-testid="users-form-floor" size="large" virtual={false} options={floors} />
            </Form.Item>
            <Form.Item name="phone" label={t('users.phone')}>
              <Input size="large" autoComplete="tel" inputMode="tel" />
            </Form.Item>
            {target ? (
              <Form.Item name="isActive" label={t('users.status')}>
                <Select size="large" virtual={false} options={[
                  { value: true, label: t('users.active') },
                  { value: false, label: t('users.inactive') },
                ]} />
              </Form.Item>
            ) : (
              <Form.Item name="password" label={t('users.password')} rules={passwordRules}>
                <Input.Password data-testid="users-form-password" size="large" autoComplete="new-password" />
              </Form.Item>
            )}
          </div>
          <Button data-testid="users-form-save" type="primary" htmlType="submit" size="large" loading={pending} block={!desktop}>
            {t('common.save')}
          </Button>
        </Form>
      )}
    </Drawer>
  );
}
