import { Typography } from 'antd';
import { useTranslation } from 'react-i18next';

export function FloorPage() {
  const { t } = useTranslation();
  return <Typography.Title level={1}>{t('floor.title')}</Typography.Title>;
}
