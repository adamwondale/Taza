import { useLogin } from '@refinedev/core';
import { Alert, Button, Card, Checkbox, Form, Input, Typography } from 'antd';
import { useTranslation } from 'react-i18next';
import type { LoginRequest } from '../../api/contracts';
import { getErrorCode } from '../../api/errors';
import { LanguageSwitch } from '../../components/LanguageSwitch';

export function LoginPage() {
  const { t, i18n } = useTranslation();
  const { mutate: login, data, isPending, error: mutationError } = useLogin<LoginRequest>();
  const error = data?.error ?? mutationError;
  const key = 'errors.' + getErrorCode(error);

  return (
    <main className="login-page">
      <Card className="login-card">
        <div className="login-language"><LanguageSwitch /></div>
        <img className="login-logo" src="/taza-logo.jpg" data-testid="login-logo" alt={t('app.title')} />
        <Typography.Title level={1}>{t('app.title')}</Typography.Title>
        <Typography.Text type="secondary">{t('login.subtitle')}</Typography.Text>
        <Form<LoginRequest>
          className="login-form"
          layout="vertical"
          initialValues={{ rememberDevice: false }}
          onFinish={(values) => login(values)}
        >
          {error && (
            <Alert
              className="form-notice"
              data-testid="login-error"
              type="error"
              showIcon
              message={i18n.exists(key) ? t(key) : t('errors.UNKNOWN')}
            />
          )}
          <Form.Item name="userName" label={t('auth.username')} rules={[{ required: true, message: t('common.required') }]}>
            <Input data-testid="login-username" size="large" autoComplete="username" autoCapitalize="none" />
          </Form.Item>
          <Form.Item name="password" label={t('auth.password')} rules={[{ required: true, message: t('common.required') }]}>
            <Input.Password data-testid="login-password" size="large" autoComplete="current-password" />
          </Form.Item>
          <Form.Item name="rememberDevice" valuePropName="checked">
            <Checkbox data-testid="login-remember">{t('auth.rememberDevice')}</Checkbox>
          </Form.Item>
          <Button data-testid="login-submit" type="primary" htmlType="submit" size="large" block loading={isPending}>
            {t('auth.signIn')}
          </Button>
        </Form>
      </Card>
    </main>
  );
}
