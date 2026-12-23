import { apiBaseUrl } from './client';
import type {
  CreateOrder,
  DesignQueueFilter,
  DesignQueueItem,
  LinkedOrderSummary,
  OrderActionRequest,
  OrderDetail,
  OrdersPage,
  UpdateOrder,
} from './contracts';
import { readProblem } from './errors';
import { triggerBlobDownload } from './reports';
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

function parsePdfFilename(contentDisposition: string | null, fallback: string): string {
  if (!contentDisposition) {
    return fallback;
  }
  const utf8Match = /filename\*=UTF-8''([^;]+)/i.exec(contentDisposition);
  if (utf8Match?.[1]) {
    try {
      return decodeURIComponent(utf8Match[1]);
    } catch {
      return fallback;
    }
  }
  const asciiMatch = /filename="?([^";]+)"?/i.exec(contentDisposition);
  return asciiMatch?.[1] ?? fallback;
}

export async function downloadQuotationPdf(orderId: string, lang = 'am'): Promise<string> {
  const normalizedLang = lang.startsWith('am') ? 'am' : 'en';
  const path = '/api/orders/' + encodeURIComponent(orderId) + '/quotation.pdf?lang=' + encodeURIComponent(normalizedLang);
  const response = await request(path);
  const fileName = parsePdfFilename(response.headers.get('content-disposition'), 'quotation.pdf');
  const blob = await response.blob();
  triggerBlobDownload(blob, fileName);
  return fileName;
}

export async function downloadDeliveryNotePdf(orderId: string, deliveryId: string, lang = 'am'): Promise<string> {
  const normalizedLang = lang.startsWith('am') ? 'am' : 'en';
  const path =
    '/api/orders/' +
    encodeURIComponent(orderId) +
    '/deliveries/' +
    encodeURIComponent(deliveryId) +
    '/note.pdf?lang=' +
    encodeURIComponent(normalizedLang);
  const response = await request(path);
  const fileName = parsePdfFilename(response.headers.get('content-disposition'), 'delivery-note.pdf');
  const blob = await response.blob();
  triggerBlobDownload(blob, fileName);
  return fileName;
}

export async function linkOrder(orderId: string, linkedOrderId: string): Promise<LinkedOrderSummary> {
  const response = await request(
    '/api/orders/' + encodeURIComponent(orderId) + '/links',
    'POST',
    { linkedOrderId },
  );
  return response.json() as Promise<LinkedOrderSummary>;
}
