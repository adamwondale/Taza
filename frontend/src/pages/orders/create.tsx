import { ArrowLeftOutlined } from '@ant-design/icons';
import { Button, Typography } from 'antd';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { OrderForm } from './OrderForm';

export function OrderCreatePage() {
  const { t } = useTranslation();

  return (
    <section className="page-stack">
      <div className="page-title">
        <Link to="/orders">
          <Button type="link" icon={<ArrowLeftOutlined />} style={{ paddingInlineStart: 0 }}>
            {t('orders.backToList')}
          </Button>
        </Link>
        <Typography.Title level={1}>{t('orders.create')}</Typography.Title>
      </div>
      <OrderForm />
    </section>
  );
}
