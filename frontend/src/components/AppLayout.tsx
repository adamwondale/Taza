import { AppstoreOutlined, MenuOutlined, ProfileOutlined, ShoppingOutlined, TeamOutlined, ToolOutlined } from '@ant-design/icons';
import { Button, Drawer, Layout, Menu, Typography } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, Outlet, useLocation } from 'react-router';
import { useSession } from '../api/session';
import { canAccess } from '../providers/accessControl';
import { AppHeader } from './AppHeader';
import { useMediaQuery } from './useMediaQuery';

const navigation = [
  { resource: 'dashboard', icon: AppstoreOutlined },
  { resource: 'orders', icon: ShoppingOutlined },
  { resource: 'floor', icon: ToolOutlined },
  { resource: 'users', icon: TeamOutlined },
  { resource: 'profile', icon: ProfileOutlined },
] as const;

export function AppLayout({ authenticated = false }: { authenticated?: boolean }) {
  const { t } = useTranslation();
  const { user } = useSession();
  const { pathname } = useLocation();
  const isDesktop = useMediaQuery('(min-width: 992px)');
  const [drawerOpen, setDrawerOpen] = useState(false);
  const brand = (
    <div className="nav-brand">
      <img src="/taza-logo.jpg" alt="" />
      <Typography.Text strong>{t('app.title')}</Typography.Text>
    </div>
  );

  const links = authenticated
    ? navigation.filter(({ resource }) => canAccess(user, resource)).map(({ resource, icon: Icon }) => ({
        key: '/' + resource,
        icon: <Icon />,
        label: (
          <Link to={'/' + resource} data-testid={'nav-item-' + resource} onClick={() => setDrawerOpen(false)}>
            {t('nav.' + resource)}
          </Link>
        ),
      }))
    : [{
        key: '/_shell',
        label: <Link to="/_shell" onClick={() => setDrawerOpen(false)}>{t('nav.home')}</Link>,
      }];
  const menu = (dark: boolean) => (
    <Menu mode="inline" theme={dark ? 'dark' : 'light'} selectedKeys={[pathname]} items={links} />
  );

  return (
    <Layout className={authenticated ? 'shell app-shell' : 'shell'}>
      {isDesktop && (
        <Layout.Sider width={224} theme={authenticated ? 'dark' : 'light'} data-testid="nav-sider">
          {brand}
          {menu(authenticated)}
        </Layout.Sider>
      )}
      <Layout className="shell-main">
        {authenticated && user ? (
          <AppHeader user={user} mobile={!isDesktop} drawerOpen={drawerOpen} openDrawer={() => setDrawerOpen(true)} />
        ) : !isDesktop && (
          <Layout.Header className="nav-header">
            <Button
              aria-label={t('nav.menu')}
              aria-expanded={drawerOpen}
              data-testid="nav-menu-button"
              icon={<MenuOutlined />}
              size="large"
              type="text"
              onClick={() => setDrawerOpen(true)}
            />
            {brand}
          </Layout.Header>
        )}
        {!isDesktop && (
          <Drawer
            data-testid="nav-drawer"
            placement="left"
            width="min(320px, 100vw)"
            open={drawerOpen}
            onClose={() => setDrawerOpen(false)}
            title={t('app.title')}
          >
            {menu(false)}
          </Drawer>
        )}
        <Layout.Content className="shell-content">
          <Outlet />
        </Layout.Content>
      </Layout>
    </Layout>
  );
}
