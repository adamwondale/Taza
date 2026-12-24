import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { useInvalidate } from '@refinedev/core';
import { App as AntApp } from 'antd';
import { useEffect, useRef } from 'react';
import { apiBaseUrl } from '../api/client';
import type { AppNotification } from '../api/notifications';
import { getAccessToken } from '../api/session';

type UseNotificationsHubOptions = {
  userId: string | undefined;
  onNotification: (item: AppNotification) => void;
};

export function useNotificationsHub({ userId, onNotification }: UseNotificationsHubOptions) {
  const invalidate = useInvalidate();
  const { notification: antNotification } = AntApp.useApp();
  const onNotificationRef = useRef(onNotification);
  onNotificationRef.current = onNotification;

  useEffect(() => {
    if (!userId) {
      return;
    }

    const token = getAccessToken();
    if (!token) {
      return;
    }

    let cancelled = false;
    const hubUrl = new URL((apiBaseUrl || '') + '/hubs/notifications', window.location.origin).toString();

    const connection = new HubConnectionBuilder()
      .withUrl(hubUrl, {
        accessTokenFactory: () => getAccessToken() ?? '',
      })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on('notification', (payload: AppNotification) => {
      if (cancelled) {
        return;
      }

      onNotificationRef.current(payload);

      antNotification.info({
        message: payload.title,
        description: payload.body,
        placement: 'bottomRight',
        duration: 4.5,
      });

      void invalidate({ resource: 'orders', invalidates: ['list', 'detail'] });
      void invalidate({ resource: 'stock', invalidates: ['list'] });
      void invalidate({ resource: 'notifications', invalidates: ['list'] });
    });

    connection.start().catch(() => {
      // Transient reconnects are handled by withAutomaticReconnect(); ignore abort on unmount.
    });

    return () => {
      cancelled = true;
      void connection.stop();
    };
  }, [userId, invalidate, antNotification]);
}
