import { apiBaseUrl } from './client';
import type { OrderDetail, StoredFile } from './contracts';
import { readProblem } from './errors';
import { authenticatedFetch } from './session';

export type ProductionTicketType = 'sample' | 'mass';
export type ProductionTicketStatus = 'queued' | 'inProgress' | 'paused' | 'ready' | 'completed' | 'closed';
export type SampleChangeScope = 'sample' | 'design';

export interface ProductionOutputDto {
  id: string;
  ticketId: string;
  date: string;
  goodQty: number;
  wasteQty: number;
  size: string | null;
  notes: string | null;
  recordedByUserId: string;
  createdAt: string;
}

export interface TicketSizeProgressDto {
  size: string;
  targetQty: number;
  goodQty: number;
  wasteQty: number;
  isComplete: boolean;
}

export interface MaterialAdjustmentInput {
  materialRequirementId: string;
  quantity: number;
  notes?: string | null;
}

export interface TicketUserDto {
  id: string;
  name: string;
}

export interface TicketMaterialDto {
  id: string;
  description: string;
  quantity: number;
  unit: string;
  source: string;
  stage: string;
  reservedQty: number;
  issuedQty: number;
}

export interface TicketSummaryDto {
  id: string;
  orderId: string;
  orderLineId: string;
  type: ProductionTicketType;
  floor: number;
  targetQty: number;
  status: ProductionTicketStatus;
  pauseReason: string | null;
  notes: string | null;
  revision: number;
  assignedUsers: TicketUserDto[];
  samplePhotos: StoredFile[];
  readyAt: string | null;
  createdAt: string;
  rowVersion: number;
  goodQty?: number;
  wasteQty?: number;
  sizeProgress?: TicketSizeProgressDto[] | null;
  outputs?: ProductionOutputDto[] | null;
}

export interface TicketDto {
  id: string;
  orderId: string;
  orderLineId: string;
  orderNo: string;
  orderTitle: string;
  clientName: string;
  type: ProductionTicketType;
  floor: number;
  targetQty: number;
  lineDescription: string;
  lineQuantity: number;
  lineUnit: string;
  sizeBreakdown: Record<string, number> | null;
  specifications: {
    description?: string | null;
    attachmentIds?: string[] | null;
  };
  deadline: string;
  priority: string;
  status: ProductionTicketStatus;
  pauseReason: string | null;
  notes: string | null;
  revision: number;
  assignedUserIds: string[];
  assignedUsers: TicketUserDto[];
  approvedProofThumbnailFileId: string | null;
  approvedProofFiles: StoredFile[];
  samplePhotos: StoredFile[];
  materials: TicketMaterialDto[];
  readyAt: string | null;
  createdAt: string;
  rowVersion: number;
  goodQty?: number;
  wasteQty?: number;
  sizeProgress?: TicketSizeProgressDto[] | null;
  outputs?: ProductionOutputDto[] | null;
}

export interface ListTicketsParams {
  floor?: 'mine' | number;
  status?: ProductionTicketStatus;
}

export interface AssignTicketInput {
  userIds: string[];
  rowVersion?: number;
}

export interface ChangeTicketStatusInput {
  status: ProductionTicketStatus;
  pauseReason?: string | null;
  rowVersion?: number;
}

export interface MarkSampleReadyInput {
  photoFileIds?: string[] | null;
  rowVersion?: number;
}

export interface LogProductionOutputInput {
  date?: string | null;
  goodQty: number;
  wasteQty: number;
  size?: string | null;
  notes?: string | null;
}

export interface CompleteTicketInput {
  reason?: string | null;
  extraIssued?: MaterialAdjustmentInput[];
  returned?: MaterialAdjustmentInput[];
  rowVersion?: number;
}

async function request(path: string, method = 'GET', body?: unknown) {
  const response = await authenticatedFetch(
    new Request(new URL(apiBaseUrl + path, window.location.origin), {
      method,
      ...(body !== undefined
        ? { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) }
        : {}),
    }),
  );
  if (!response.ok) {
    throw await readProblem(response);
  }
  return response;
}

export async function listTickets(params?: ListTicketsParams): Promise<TicketDto[]> {
  const query = new URLSearchParams();
  if (params?.floor !== undefined) {
    query.set('floor', String(params.floor));
  }
  if (params?.status) {
    query.set('status', params.status);
  }
  const suffix = query.toString();
  const response = await request('/api/tickets' + (suffix ? '?' + suffix : ''));
  return response.json() as Promise<TicketDto[]>;
}

export async function listTicketOperators(floor?: number): Promise<TicketUserDto[]> {
  const query = floor !== undefined ? '?floor=' + encodeURIComponent(String(floor)) : '';
  const response = await request('/api/tickets/operators' + query);
  return response.json() as Promise<TicketUserDto[]>;
}

export async function getTicket(id: string): Promise<TicketDto> {
  const response = await request('/api/tickets/' + encodeURIComponent(id));
  return response.json() as Promise<TicketDto>;
}

export async function assignTicket(id: string, body: AssignTicketInput): Promise<TicketDto> {
  const response = await request('/api/tickets/' + encodeURIComponent(id) + '/assign', 'POST', body);
  return response.json() as Promise<TicketDto>;
}

export async function changeTicketStatus(id: string, body: ChangeTicketStatusInput): Promise<TicketDto> {
  const response = await request('/api/tickets/' + encodeURIComponent(id) + '/status', 'POST', body);
  return response.json() as Promise<TicketDto>;
}

export async function addTicketPhotos(
  id: string,
  fileIds: string[],
  rowVersion?: number,
): Promise<TicketDto> {
  const response = await request('/api/tickets/' + encodeURIComponent(id) + '/photos', 'POST', {
    fileIds,
    ...(rowVersion !== undefined ? { rowVersion } : {}),
  });
  return response.json() as Promise<TicketDto>;
}

export async function markSampleReady(
  id: string,
  body?: MarkSampleReadyInput,
): Promise<TicketDto> {
  const response = await request(
    '/api/tickets/' + encodeURIComponent(id) + '/mark-sample-ready',
    'POST',
    body ?? {},
  );
  return response.json() as Promise<TicketDto>;
}

export async function logProductionOutput(
  id: string,
  body: LogProductionOutputInput,
): Promise<TicketDto> {
  const response = await request(
    '/api/tickets/' + encodeURIComponent(id) + '/outputs',
    'POST',
    body,
  );
  return response.json() as Promise<TicketDto>;
}

export async function completeTicket(
  id: string,
  body?: CompleteTicketInput,
): Promise<TicketDto> {
  const response = await request(
    '/api/tickets/' + encodeURIComponent(id) + '/complete',
    'POST',
    body ?? {},
  );
  return response.json() as Promise<TicketDto>;
}

export async function updateSampleRequired(
  orderId: string,
  sampleRequired: boolean,
  rowVersion?: number,
): Promise<OrderDetail> {
  const response = await request(
    '/api/orders/' + encodeURIComponent(orderId) + '/sample-required',
    'PATCH',
    {
      sampleRequired,
      ...(rowVersion !== undefined ? { rowVersion } : {}),
    },
  );
  return response.json() as Promise<OrderDetail>;
}
