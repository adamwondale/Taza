import { apiBaseUrl } from './client';
import { readProblem } from './errors';
import { authenticatedFetch } from './session';

export interface AuditLogDto {
  id: string;
  userId: string | null;
  userName: string | null;
  entityName: string;
  entityId: string;
  action: string;
  oldValuesJson: string | null;
  newValuesJson: string | null;
  at: string;
}

export interface AuditLogPage {
  items: AuditLogDto[];
  total: number;
}

export interface AuditLogQueryParams {
  entity?: string;
  entityId?: string;
  userId?: string;
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
}

export async function listAuditLogs(params: AuditLogQueryParams = {}): Promise<AuditLogPage> {
  const search = new URLSearchParams();
  if (params.entity) search.set('entity', params.entity);
  if (params.entityId) search.set('entityId', params.entityId);
  if (params.userId) search.set('userId', params.userId);
  if (params.from) search.set('from', params.from);
  if (params.to) search.set('to', params.to);
  if (params.page) search.set('page', String(params.page));
  if (params.pageSize) search.set('pageSize', String(params.pageSize));
  const qs = search.toString();
  const path = '/api/audit' + (qs ? `?${qs}` : '');
  const response = await authenticatedFetch(
    new Request(new URL(apiBaseUrl + path, window.location.origin), { method: 'GET' }),
  );
  if (!response.ok) {
    throw await readProblem(response);
  }
  return response.json() as Promise<AuditLogPage>;
}
