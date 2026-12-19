import { apiBaseUrl } from './client';
import type {
  CreateOrder,
  DesignQueueFilter,
  DesignQueueItem,
  OrderActionRequest,
  OrderDetail,
  OrdersPage,
  UpdateOrder,
} from './contracts';
import { readProblem } from './errors';
import { authenticatedFetch } from './session';

async function request(path: string, method = 'GET', body?: unknown) {
  const response = await authenticatedFetch(new Request(new URL(apiBaseUrl + path, window.location.origin), {
    method,
    ...(body !== undefined ? { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) } : {}),
  }));
  if (!response.ok) {
    throw await readProblem(response);
  }
  return response;
}

export async function listOrders(parameters: URLSearchParams): Promise<OrdersPage> {
  const response = await request('/api/orders?' + parameters.toString());
  return response.json() as Promise<OrdersPage>;
}

export async function getOrder(id: string): Promise<OrderDetail> {
  const response = await request('/api/orders/' + encodeURIComponent(id));
  return response.json() as Promise<OrderDetail>;
}

export async function createOrder(body: CreateOrder): Promise<OrderDetail> {
  const response = await request('/api/orders', 'POST', body);
  return response.json() as Promise<OrderDetail>;
}

export async function updateOrder(id: string, body: UpdateOrder): Promise<OrderDetail> {
  const response = await request('/api/orders/' + encodeURIComponent(id), 'PATCH', body);
  return response.json() as Promise<OrderDetail>;
}

export async function runOrderAction(
  id: string,
  action: string,
  body?: OrderActionRequest,
): Promise<OrderDetail> {
  const response = await request(
    '/api/orders/' + encodeURIComponent(id) + '/actions/' + encodeURIComponent(action),
    'POST',
    body ?? {},
  );
  return response.json() as Promise<OrderDetail>;
}

export async function duplicateOrder(id: string): Promise<OrderDetail> {
  const response = await request('/api/orders/' + encodeURIComponent(id) + '/duplicate', 'POST');
  return response.json() as Promise<OrderDetail>;
}

export async function listDesignQueue(assignee: DesignQueueFilter = 'me'): Promise<DesignQueueItem[]> {
  const response = await request('/api/design-queue?assignee=' + encodeURIComponent(assignee));
  return response.json() as Promise<DesignQueueItem[]>;
}

export async function selfAssignOrder(id: string, rowVersion?: number): Promise<OrderDetail> {
  const response = await request(
    '/api/orders/' + encodeURIComponent(id) + '/self-assign',
    'POST',
    rowVersion !== undefined ? { rowVersion } : {},
  );
  return response.json() as Promise<OrderDetail>;
}
