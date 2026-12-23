import { AppstoreOutlined, AuditOutlined, BarChartOutlined, ContactsOutlined, DatabaseOutlined, DollarOutlined, HighlightOutlined, InboxOutlined, MenuFoldOutlined, MenuOutlined, MenuUnfoldOutlined, ProfileOutlined, ShopOutlined, ShoppingOutlined, TeamOutlined, ToolOutlined } from '@ant-design/icons';
import { Button, Drawer, Layout, Menu, Typography } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, Outlet, useLocation } from 'react-router';
import { useSession } from '../api/session';
import { canAccess } from '../providers/accessControl';
import { AppHeader } from './AppHeader';
import { useMediaQuery } from './useMediaQuery';

const COLLAPSED_KEY = 'taza_sider_collapsed';

const navigation = [
  { resource: 'dashboard', icon: AppstoreOutlined },
  { resource: 'clients', icon: ContactsOutlined },
  { resource: 'orders', icon: ShoppingOutlined },
  { resource: 'design-queue', icon: HighlightOutlined },
  { resource: 'items', icon: InboxOutlined },
  { resource: 'stock', icon: DatabaseOutlined },
  { resource: 'suppliers', icon: ShopOutlined },
  { resource: 'floor', icon: ToolOutlined },
  { resource: 'receivables', icon: DollarOutlined },
  { resource: 'reports', icon: BarChartOutlined },
  { resource: 'audit', icon: AuditOutlined },
  { resource: 'users', icon: TeamOutlined },
  { resource: 'profile', icon: ProfileOutlined },
] as const;

export function AppLayout({ authenticated = false }: { authenticated?: boolean }) {
  const { t } = useTranslation();
  const { user } = useSession();
  const { pathname } = useLocation();
  const isDesktop = useMediaQuery('(min-width: 992px)');
  const [drawerOpen, setDrawerOpen] = useState(false);
  const [collapsed, setCollapsed] = useState(() => window.localStorage.getItem(COLLAPSED_KEY) === '1');
  const toggleCollapsed = () => {
    const next = !collapsed;
    setCollapsed(next);
    window.localStorage.setItem(COLLAPSED_KEY, next ? '1' : '0');
  };
  const brand = (dark: boolean, markOnly = false) => (
    <div className={markOnly ? 'nav-brand nav-brand-collapsed' : 'nav-brand'}>
      <img src={dark ? '/taza-mark-white.png' : '/taza-mark.png'} alt="" />
      {!markOnly && <Typography.Text strong>{t('app.title')}</Typography.Text>}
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
  const activeKey = '/' + (pathname.split('/')[1] || 'dashboard');
  const menu = (dark: boolean) => (
    <Menu mode="inline" theme={dark ? 'dark' : 'light'} selectedKeys={[activeKey]} items={links} />
  );

  return (
    <Layout className={authenticated ? 'shell app-shell' : 'shell'}>
      {isDesktop && (
        <Layout.Sider
          className="nav-sider"
          width={224}
          collapsedWidth={72}
          collapsible
          collapsed={collapsed}
          trigger={null}
          theme={authenticated ? 'dark' : 'light'}
          data-testid="nav-sider"
        >
          {brand(authenticated, collapsed)}
          <div className="nav-sider-menu">{menu(authenticated)}</div>
          <Button
            className="nav-collapse"
            data-testid="nav-collapse"
            type="text"
            size="large"
            block
            icon={collapsed ? <MenuUnfoldOutlined /> : <MenuFoldOutlined />}
            aria-label={collapsed ? t('nav.expand') : t('nav.collapse')}
            aria-expanded={!collapsed}
            title={collapsed ? t('nav.expand') : t('nav.collapse')}
            onClick={toggleCollapsed}
          />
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
            {brand(false)}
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
