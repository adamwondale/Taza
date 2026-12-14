import { Refine } from '@refinedev/core';
import routerProvider from '@refinedev/react-router';
import { Alert, App as AntApp, ConfigProvider, Spin, Typography } from 'antd';
import { useEffect } from 'react';
import { useTranslation } from 'react-i18next';
import { BrowserRouter, Navigate, Outlet, Route, Routes } from 'react-router';
import { checkSession, useSession } from './api/session';
import { AppLayout } from './components/AppLayout';
import { DashboardPage } from './pages/dashboard';
import { FloorPage } from './pages/floor';
import { LoginPage } from './pages/login';
import { ProfilePage } from './pages/profile';
import { ShellTestPage } from './pages/shell-test';
import { UsersPage } from './pages/users';
import { accessControlProvider, canAccess } from './providers/accessControl';
import type { Resource } from './providers/accessControl';
import { authProvider } from './providers/authProvider';
import { dataProvider } from './providers/dataProvider';
import i18n from './providers/i18n';

const resources = [
  { name: 'dashboard', list: '/dashboard' },
  { name: 'orders', list: '/orders' },
  { name: 'floor', list: '/floor' },
  { name: 'users', list: '/users' },
  { name: 'profile', list: '/profile' },
];

const i18nProvider = {
  translate: (key: string, options?: Record<string, unknown>, defaultValue?: string) => i18n.t(key, {
    ...options,
    defaultValue: defaultValue ?? key,
  }),
  changeLocale: (language: string) => i18n.changeLanguage(language),
  getLocale: () => i18n.resolvedLanguage ?? 'en',
};

function RequireSession() {
  const { t } = useTranslation();
  const { status } = useSession();
  useEffect(() => { void checkSession(); }, []);
  if (status === 'unchecked') {
    return <main className="session-loading"><Spin aria-label={t('auth.session')} /></main>;
  }
  return status === 'authenticated' ? <Outlet /> : <Navigate to="/login" replace />;
}

function RequireResource({ resource }: { resource: Resource }) {
  const { user } = useSession();
  const { t } = useTranslation();
  return canAccess(user, resource) ? <Outlet /> : <Alert showIcon type="error" message={t('errors.AUTH_FORBIDDEN')} />;
}

function OrdersPage() {
  const { t } = useTranslation();
  return <Typography.Title level={1}>{t('orders.title')}</Typography.Title>;
}

export function App() {
  return (
    <ConfigProvider
      theme={{ token: {
        colorPrimary: '#111111',
        colorBgBase: '#ffffff',
        fontFamily: 'var(--taza-font)',
        fontSize: 14,
        controlHeightLG: 44,
      } }}
    >
      <AntApp>
        <BrowserRouter>
          <Refine
            routerProvider={routerProvider}
            dataProvider={dataProvider}
            authProvider={authProvider}
            accessControlProvider={accessControlProvider}
            i18nProvider={i18nProvider}
            resources={resources}
            options={{ disableTelemetry: true }}
          >
            <Routes>
              <Route path="/" element={<Navigate to="/login" replace />} />
              <Route path="/login" element={<LoginPage />} />
              <Route element={<AppLayout />}>
                <Route path="/_shell" element={<ShellTestPage />} />
              </Route>
              <Route element={<RequireSession />}>
                <Route element={<AppLayout authenticated />}>
                  <Route path="/dashboard" element={<DashboardPage />} />
                  <Route path="/profile" element={<ProfilePage />} />
                  <Route element={<RequireResource resource="floor" />}>
                    <Route path="/floor" element={<FloorPage />} />
                  </Route>
                  <Route element={<RequireResource resource="orders" />}>
                    <Route path="/orders" element={<OrdersPage />} />
                  </Route>
                  <Route element={<RequireResource resource="users" />}>
                    <Route path="/users" element={<UsersPage />} />
                  </Route>
                </Route>
              </Route>
              <Route path="*" element={<Navigate to="/" replace />} />
            </Routes>
          </Refine>
        </BrowserRouter>
      </AntApp>
    </ConfigProvider>
  );
}
