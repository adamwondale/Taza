import { Refine } from '@refinedev/core';
import routerProvider from '@refinedev/react-router';
import { Alert, App as AntApp, ConfigProvider, Spin } from 'antd';
import { useEffect } from 'react';
import { useTranslation } from 'react-i18next';
import { BrowserRouter, Navigate, Outlet, Route, Routes } from 'react-router';
import { checkSession, useSession } from './api/session';
import { AppLayout } from './components/AppLayout';
import { AuditPage } from './pages/audit';
import { ClientsPage } from './pages/clients';
import { ClientShowPage } from './pages/clients/show';
import { DashboardPage } from './pages/dashboard';
import { DesignQueuePage } from './pages/design-queue';
import { FloorPage } from './pages/floor';
import { ItemsPage } from './pages/items';
import { ItemShowPage } from './pages/items/show';
import { LoginPage } from './pages/login';
import { OrdersPage } from './pages/orders';
import { OrderCreatePage } from './pages/orders/create';
import { OrderEditPage } from './pages/orders/edit';
import { OrderShowPage } from './pages/orders/show';
import { ProfilePage } from './pages/profile';
import { ReceivablesPage } from './pages/receivables';
import { ReportsPage } from './pages/reports';
import { ShellTestPage } from './pages/shell-test';
import { StockPage } from './pages/stock';
import { SuppliersPage } from './pages/suppliers';
import { UsersPage } from './pages/users';
import { accessControlProvider, canAccess } from './providers/accessControl';
import type { Resource } from './providers/accessControl';
import { authProvider } from './providers/authProvider';
import { dataProvider } from './providers/dataProvider';
import i18n from './providers/i18n';
import { tazaTheme } from './theme';

const resources = [
  { name: 'dashboard', list: '/dashboard' },
  { name: 'clients', list: '/clients', show: '/clients/:id' },
  { name: 'orders', list: '/orders', create: '/orders/create', show: '/orders/:id', edit: '/orders/:id/edit' },
  { name: 'design-queue', list: '/design-queue' },
  { name: 'items', list: '/items', show: '/items/:id' },
  { name: 'stock', list: '/stock' },
  { name: 'suppliers', list: '/suppliers' },
  { name: 'floor', list: '/floor' },
  { name: 'receivables', list: '/receivables' },
  { name: 'reports', list: '/reports' },
  { name: 'audit', list: '/audit' },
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

function RequirePermission({ permission }: { permission: string }) {
  const { user } = useSession();
  const { t } = useTranslation();
  return user?.permissions.includes(permission) ? <Outlet /> : <Alert showIcon type="error" message={t('errors.AUTH_FORBIDDEN')} />;
}

export function App() {
  return (
    <ConfigProvider
      theme={tazaTheme}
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
                  <Route element={<RequireResource resource="clients" />}>
                    <Route path="/clients" element={<ClientsPage />} />
                    <Route path="/clients/:id" element={<ClientShowPage />} />
                  </Route>
                  <Route element={<RequireResource resource="items" />}>
                    <Route path="/items" element={<ItemsPage />} />
                    <Route path="/items/:id" element={<ItemShowPage />} />
                  </Route>
                  <Route element={<RequireResource resource="stock" />}>
                    <Route path="/stock" element={<StockPage />} />
                  </Route>
                  <Route element={<RequireResource resource="suppliers" />}>
                    <Route path="/suppliers" element={<SuppliersPage />} />
                  </Route>
                  <Route element={<RequireResource resource="floor" />}>
                    <Route path="/floor" element={<FloorPage />} />
                  </Route>
                  <Route element={<RequireResource resource="receivables" />}>
                    <Route path="/receivables" element={<ReceivablesPage />} />
                  </Route>
                  <Route element={<RequireResource resource="reports" />}>
                    <Route path="/reports" element={<ReportsPage />} />
                  </Route>
                  <Route element={<RequireResource resource="audit" />}>
                    <Route path="/audit" element={<AuditPage />} />
                  </Route>
                  <Route element={<RequireResource resource="orders" />}>
                    <Route path="/orders" element={<OrdersPage />} />
                    <Route path="/orders/:id" element={<OrderShowPage />} />
                    <Route element={<RequirePermission permission="orders.create" />}>
                      <Route path="/orders/create" element={<OrderCreatePage />} />
                      <Route path="/orders/:id/edit" element={<OrderEditPage />} />
                    </Route>
                  </Route>
                  <Route element={<RequireResource resource="design-queue" />}>
                    <Route path="/design-queue" element={<DesignQueuePage />} />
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
