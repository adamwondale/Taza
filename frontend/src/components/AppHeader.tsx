import { BellOutlined, CheckOutlined, LogoutOutlined, MenuOutlined, UserOutlined } from '@ant-design/icons';
import { useLogout } from '@refinedev/core';
import { Alert, Badge, Button, Drawer, Dropdown, Empty, Layout, List, Space, Tag, Typography } from 'antd';
import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { AuthUser } from '../api/contracts';
import { listNotifications, markAllNotificationsRead, markNotificationRead } from '../api/notifications';
import type { AppNotification } from '../api/notifications';
import { useNotificationsHub } from '../hooks/useNotificationsHub';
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
  const [notifOpen, setNotifOpen] = useState(false);
  const [notifications, setNotifications] = useState<AppNotification[]>([]);
  const [notifLoading, setNotifLoading] = useState(false);
  const [notifError, setNotifError] = useState<string | null>(null);
  const [markingId, setMarkingId] = useState<string | null>(null);
  const [markingAll, setMarkingAll] = useState(false);

  const loadNotifications = useCallback(async () => {
    setNotifLoading(true);
    setNotifError(null);
    try {
      const data = await listNotifications();
      setNotifications(data);
    } catch (failure) {
      setNotifError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setNotifLoading(false);
    }
  }, [t]);

  useEffect(() => {
    setNotifications([]);
    void loadNotifications();
  }, [user.id, loadNotifications]);

  const handleIncomingNotification = useCallback((incoming: AppNotification) => {
    setNotifications((current) => {
      if (current.some((item) => item.id === incoming.id)) {
        return current;
      }
      return [incoming, ...current];
    });
  }, []);

  useNotificationsHub({
    userId: user.id,
    onNotification: handleIncomingNotification,
  });

  async function handleOpenNotifications() {
    setNotifOpen(true);
    await loadNotifications();
  }

  async function handleMarkRead(id: string) {
    setMarkingId(id);
    try {
      const updated = await markNotificationRead(id);
      setNotifications((current) => current.map((n) => (n.id === id ? updated : n)));
    } catch (failure) {
      setNotifError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setMarkingId(null);
    }
  }

  async function handleMarkAllRead() {
    setMarkingAll(true);
    setNotifError(null);
    try {
      await markAllNotificationsRead();
      setNotifications((current) => current.map((n) => ({ ...n, isRead: true })));
    } catch (failure) {
      setNotifError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
    } finally {
      setMarkingAll(false);
    }
  }

  const unreadCount = notifications.filter((n) => !n.isRead).length;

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
        <span data-testid="notifications-button" className="notif-bell-wrapper">
          <Badge
            count={unreadCount > 0 ? (
              <span data-testid="notif-count" className="notif-count-badge">
                {unreadCount}
              </span>
            ) : 0}
            offset={[-4, 4]}
          >
            <Button
              aria-label={t('notifications.open')}
              data-testid="notif-bell"
              size="large"
              type="text"
              icon={<BellOutlined />}
              onClick={() => void handleOpenNotifications()}
            />
          </Badge>
        </span>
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
      <Drawer
        data-testid="notif-drawer"
        title={t('notifications.title')}
        extra={unreadCount > 0 ? (
          <Button
            data-testid="notif-mark-all"
            size="small"
            type="link"
            icon={<CheckOutlined />}
            loading={markingAll}
            onClick={() => void handleMarkAllRead()}
          >
            {t('notifications.markAllRead')}
          </Button>
        ) : null}
        placement={mobile ? 'bottom' : 'right'}
        width={mobile ? '100%' : 400}
        height={mobile ? 'auto' : undefined}
        open={notifOpen}
        onClose={() => setNotifOpen(false)}
        styles={{ body: { maxHeight: '80vh', overflowY: 'auto', overflowX: 'hidden' } }}
      >
        <div data-testid="notifications-list" className="notifications-drawer-content">
          {notifError && <Alert showIcon type="error" message={notifError} style={{ marginBottom: 12 }} />}
          <List<AppNotification>
            loading={notifLoading}
            dataSource={notifications}
            rowKey={(item) => item.id}
            locale={{ emptyText: <Empty description={t('notifications.empty')} /> }}
            renderItem={(item) => (
              <List.Item
                data-testid="notif-item"
                className={item.isRead ? 'notification-item' : 'notification-item notification-item-unread'}
              >
                <div className="notification-item-body">
                  <Space size={6} wrap>
                    <Typography.Text strong className="notification-item-text">{item.title}</Typography.Text>
                    {!item.isRead && <Tag color="processing">{t('notifications.unread')}</Tag>}
                  </Space>
                  <Typography.Text type="secondary" className="notification-item-text">{item.body}</Typography.Text>
                  {!item.isRead && (
                    <Button
                      size="small"
                      type="link"
                      icon={<CheckOutlined />}
                      loading={markingId === item.id}
                      onClick={() => void handleMarkRead(item.id)}
                      style={{ paddingInline: 0, alignSelf: 'flex-start' }}
                    >
                      {t('notifications.markRead')}
                    </Button>
                  )}
                </div>
              </List.Item>
            )}
          />
        </div>
      </Drawer>
    </Layout.Header>
  );
}
