import { apiBaseUrl } from './client';
import { readProblem } from './errors';
import { authenticatedFetch } from './session';

export type StockState = 'Ok' | 'Low' | 'Out';
export type StockMovementType = 'StockIn' | 'Reserve' | 'Release' | 'Issue' | 'Damage' | 'Adjustment' | 'TransferOut' | 'TransferIn';
export type DamageRequestStatus = 'Pending' | 'Approved' | 'Rejected';
export type TransferStatus = 'InTransit' | 'Received';

export type StockBalance = {
  itemId: string;
  itemCode: string;
  itemNameEn: string;
  itemNameAm: string;
  unit: string;
  locationId: string;
  locationCode: string;
  locationNameEn: string;
  locationNameAm: string;
  onHand: number;
  reserved: number;
  available: number;
  reorderLevel: number;
  state: StockState;
};

export type StockMovement = {
  id: string;
  itemId: string;
  itemCode: string;
  itemNameEn: string;
  itemNameAm: string;
  locationId: string;
  locationCode: string;
  type: StockMovementType;
  quantity: number;
  unitCost?: number;
  orderId: string | null;
  reference: string | null;
  reason: string | null;
  supplierId: string | null;
  approvedBy: string | null;
  movementDate: string | null;
  at: string;
};

export type DamageRequest = {
  id: string;
  itemId: string;
  itemCode: string;
  itemNameEn: string;
  itemNameAm: string;
  locationId: string;
  locationCode: string;
  quantity: number;
  reason: string;
  photoFileId: string;
  status: DamageRequestStatus;
  requestedBy: string;
  requestedByName: string | null;
  requestedAt: string;
  decidedBy: string | null;
  decidedByName: string | null;
  decidedAt: string | null;
  decisionNote: string | null;
  movementId: string | null;
};

export type StockTransfer = {
  id: string;
  itemId: string;
  itemCode: string;
  itemNameEn: string;
  itemNameAm: string;
  fromLocationId: string;
  fromLocationCode: string;
  toLocationId: string;
  toLocationCode: string;
  quantity: number;
  status: TransferStatus;
  outMovementId: string;
  inMovementId: string | null;
  createdBy: string;
  createdAt: string;
  receivedBy: string | null;
  receivedAt: string | null;
};

export type StockCountLineInput = {
  itemId: string;
  countedQty: number;
  reason?: string | null;
};

export type StockCountLine = {
  id: string;
  itemId: string;
  itemCode: string;
  itemNameEn: string;
  itemNameAm: string;
  systemQty: number;
  countedQty: number;
  variance: number;
  reason: string | null;
  adjustmentMovementId: string | null;
};

export type StockCount = {
  id: string;
  locationId: string;
  locationCode: string;
  countedBy: string;
  at: string;
  lines: StockCountLine[];
};

export type StockInInput = {
  itemId: string;
  locationCode: string;
  quantity: number;
  unitCost?: number | null;
  supplierId?: string | null;
  reference?: string | null;
  date?: string | null;
};

export type CreateDamageRequestInput = {
  itemId: string;
  locationCode: string;
  quantity: number;
  reason: string;
  photoFileId: string;
};

export type DecideDamageRequestInput = {
  decision: 'approve' | 'reject';
  note?: string | null;
};

export type CreateTransferInput = {
  itemId: string;
  from: string;
  to: string;
  quantity: number;
};

export type SubmitStockCountInput = {
  locationCode: string;
  lines: StockCountLineInput[];
};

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

export async function listStockBalances(params?: { location?: string; item?: string; state?: string }): Promise<StockBalance[]> {
  const search = new URLSearchParams();
  if (params?.location) search.set('location', params.location);
  if (params?.item) search.set('item', params.item);
  if (params?.state) search.set('state', params.state);
  const qs = search.toString();
  const response = await request('/api/stock' + (qs ? '?' + qs : ''));
  return response.json() as Promise<StockBalance[]>;
}

export async function recordStockIn(body: StockInInput): Promise<StockBalance> {
  const response = await request('/api/stock/in', 'POST', body);
  return response.json() as Promise<StockBalance>;
}

export async function listStockMovements(params?: { itemId?: string; location?: string; from?: string; to?: string }): Promise<StockMovement[]> {
  const search = new URLSearchParams();
  if (params?.itemId) search.set('itemId', params.itemId);
  if (params?.location) search.set('location', params.location);
  if (params?.from) search.set('from', params.from);
  if (params?.to) search.set('to', params.to);
  const qs = search.toString();
  const response = await request('/api/stock/movements' + (qs ? '?' + qs : ''));
  return response.json() as Promise<StockMovement[]>;
}

export async function listDamageRequests(params?: { status?: string; location?: string }): Promise<DamageRequest[]> {
  const search = new URLSearchParams();
  if (params?.status) search.set('status', params.status);
  if (params?.location) search.set('location', params.location);
  const qs = search.toString();
  const response = await request('/api/stock/damage-requests' + (qs ? '?' + qs : ''));
  return response.json() as Promise<DamageRequest[]>;
}

export async function createDamageRequest(body: CreateDamageRequestInput): Promise<DamageRequest> {
  const response = await request('/api/stock/damage-requests', 'POST', body);
  return response.json() as Promise<DamageRequest>;
}

export async function decideDamageRequest(id: string, body: DecideDamageRequestInput): Promise<DamageRequest> {
  const response = await request('/api/stock/damage-requests/' + encodeURIComponent(id) + '/decision', 'POST', body);
  return response.json() as Promise<DamageRequest>;
}

export async function listTransfers(params?: { status?: string; location?: string }): Promise<StockTransfer[]> {
  const search = new URLSearchParams();
  if (params?.status) search.set('status', params.status);
  if (params?.location) search.set('location', params.location);
  const qs = search.toString();
  const response = await request('/api/stock/transfers' + (qs ? '?' + qs : ''));
  return response.json() as Promise<StockTransfer[]>;
}

export async function createTransfer(body: CreateTransferInput): Promise<StockTransfer> {
  const response = await request('/api/stock/transfers', 'POST', body);
  return response.json() as Promise<StockTransfer>;
}

export async function receiveTransfer(id: string): Promise<StockTransfer> {
  const response = await request('/api/stock/transfers/' + encodeURIComponent(id) + '/receive', 'POST');
  return response.json() as Promise<StockTransfer>;
}

export async function submitStockCount(body: SubmitStockCountInput): Promise<StockCount> {
  const response = await request('/api/stock/counts', 'POST', body);
  return response.json() as Promise<StockCount>;
}

export async function getStockCount(id: string): Promise<StockCount> {
  const response = await request('/api/stock/counts/' + encodeURIComponent(id));
  return response.json() as Promise<StockCount>;
}
