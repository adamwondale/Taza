import { Refine } from '@refinedev/core';
import routerProvider from '@refinedev/react-router';
import { ConfigProvider } from 'antd';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router';
import { AppLayout } from './components/AppLayout';
import { LoginPage } from './pages/login';
import { ShellTestPage } from './pages/shell-test';
import { dataProvider } from './providers/dataProvider';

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
      <BrowserRouter>
        <Refine routerProvider={routerProvider} dataProvider={dataProvider} options={{ disableTelemetry: true }}>
          <Routes>
            <Route path="/" element={<Navigate to="/login" replace />} />
            <Route path="/login" element={<LoginPage />} />
            <Route element={<AppLayout />}>
              <Route path="/_shell" element={<ShellTestPage />} />
            </Route>
          </Routes>
        </Refine>
      </BrowserRouter>
    </ConfigProvider>
  );
}
