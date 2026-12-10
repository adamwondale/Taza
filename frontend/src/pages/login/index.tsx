import { Card, Typography } from 'antd';
import { useTranslation } from 'react-i18next';

export function LoginPage() {
  const { t } = useTranslation();

  return (
    <main className="login-page">
      <Card className="login-card">
        <img className="login-logo" src="/taza-logo.jpg" data-testid="login-logo" alt={t('app.title')} />
        <Typography.Title level={1}>{t('app.title')}</Typography.Title>
        <Typography.Text type="secondary">{t('login.subtitle')}</Typography.Text>
      </Card>
    </main>
  );
}
