import { LogoutOutlined, MenuOutlined, UserOutlined } from '@ant-design/icons';
import { useLogout } from '@refinedev/core';
import { Button, Dropdown, Layout, Typography } from 'antd';
import { useTranslation } from 'react-i18next';
import type { AuthUser } from '../api/contracts';
import { LanguageSwitch } from './LanguageSwitch';

type AppHeaderProps = {
  user: AuthUser;
  mobile: boolean;
  drawerOpen: boolean;
  openDrawer: () => void;
};

export function AppHeader({ user, mobile, drawerOpen, openDrawer }: AppHeaderProps) {
  const { t } = useTranslation();
  const { mutate: logout, isPending } = useLogout();

  return (
    <Layout.Header className="nav-header app-header">
      {mobile && (
        <Button
          aria-label={t('nav.menu')}
          aria-expanded={drawerOpen}
          data-testid="nav-menu-button"
          icon={<MenuOutlined />}
          size="large"
          type="text"
          onClick={openDrawer}
        />
      )}
      <Typography.Text className="app-header-title" strong>{t('app.title')}</Typography.Text>
      <div className="app-header-actions">
        <LanguageSwitch />
        <Dropdown
          trigger={['click']}
          menu={{ items: [{
            key: 'logout',
            label: <span data-testid="logout">{t('auth.logout')}</span>,
            icon: <LogoutOutlined />,
            onClick: () => logout(),
          }] }}
        >
          <Button data-testid="user-menu" size="large" type="text" icon={<UserOutlined />} loading={isPending}>
            <span className="username-label">{user.userName}</span>
          </Button>
        </Dropdown>
      </div>
    </Layout.Header>
  );
}
