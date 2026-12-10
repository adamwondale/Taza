import { MenuOutlined } from '@ant-design/icons';
import { Button, Drawer, Layout, Menu, Typography } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, Outlet } from 'react-router';
import { useMediaQuery } from './useMediaQuery';

export function AppLayout() {
  const { t } = useTranslation();
  const isDesktop = useMediaQuery('(min-width: 992px)');
  const [drawerOpen, setDrawerOpen] = useState(false);
  const brand = (
    <div className="nav-brand">
      <img src="/taza-logo.jpg" alt="" />
      <Typography.Text strong>{t('app.title')}</Typography.Text>
    </div>
  );
  const navigation = (
    <Menu mode="inline" items={[{
      key: 'home',
      label: <Link to="/_shell" onClick={() => setDrawerOpen(false)}>{t('nav.home')}</Link>,
    }]} />
  );

  return (
    <Layout style={{ minHeight: '100vh' }}>
      {isDesktop ? (
        <Layout.Sider width={240} theme="light" data-testid="nav-sider">
          {brand}
          {navigation}
        </Layout.Sider>
      ) : (
        <Layout.Header className="nav-header">
          <Button
            aria-label={t('nav.menu')}
            aria-expanded={drawerOpen}
            data-testid="nav-menu-button"
            icon={<MenuOutlined />}
            size="large"
            type="text"
            style={{ minWidth: 44, minHeight: 44 }}
            onClick={() => setDrawerOpen(true)}
          />
          {brand}
          <Drawer
            data-testid="nav-drawer"
            placement="left"
            width="min(320px, 100vw)"
            open={drawerOpen}
            onClose={() => setDrawerOpen(false)}
            title={t('app.title')}
          >
            {navigation}
          </Drawer>
        </Layout.Header>
      )}
      <Layout.Content className="shell-content">
        <Outlet />
      </Layout.Content>
    </Layout>
  );
}
