import { Card } from 'antd';
import { useTranslation } from 'react-i18next';

export function ShellTestPage() {
  const { t } = useTranslation();
  return <Card data-testid="shell-content">{t('nav.shellTitle')}</Card>;
}
