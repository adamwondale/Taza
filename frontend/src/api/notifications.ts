import { apiBaseUrl } from './client';
import { readProblem } from './errors';
import { authenticatedFetch } from './session';

export type AppNotification = {
  id: string;
  type: string;
  title: string;
  body: string;
  entityType: string | null;
  entityId: string | null;
  isRead: boolean;
  createdAt: string;
};

async function request(path: string, method = 'GET') {
  const response = await authenticatedFetch(new Request(new URL(apiBaseUrl + path, window.location.origin), {
    method,
  }));
  if (!response.ok) {
    throw await readProblem(response);
  }
  return response;
}

export async function listNotifications(unreadOnly = false): Promise<AppNotification[]> {
  const qs = unreadOnly ? '?unreadOnly=true' : '';
  const response = await request('/api/notifications' + qs);
  return response.json() as Promise<AppNotification[]>;
}

export async function markNotificationRead(id: string): Promise<AppNotification> {
  const response = await request('/api/notifications/' + encodeURIComponent(id) + '/read', 'POST');
  return response.json() as Promise<AppNotification>;
}

export async function markAllNotificationsRead(): Promise<{ updated: number }> {
  const response = await request('/api/notifications/read-all', 'POST');
  return response.json() as Promise<{ updated: number }>;
}
