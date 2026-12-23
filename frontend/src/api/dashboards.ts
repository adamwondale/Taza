import { apiBaseUrl } from './client';
import { readProblem } from './errors';
import { authenticatedFetch } from './session';

export interface ManagerDashboardDto {
  countsByStatus: Record<string, number>;
  overdueCount: number;
  awaitingClientDecisionCount: number;
  readyToAuthorizeCount: number;
  readyForDeliveryCount: number;
  stockAlertsCount: number;
  receivablesTotal?: number;
}

export interface FloorTicketSummaryDto {
  id: string;
  orderId: string;
  orderNo: string;
  orderTitle: string;
  type: string;
  status: string;
  deadline: string;
  targetQty: number;
  pauseReason?: string | null;
}

export interface FloorStoreAlertDto {
  itemId: string;
  itemCode: string;
  itemNameEn: string;
  itemNameAm: string;
  locationCode: string;
  availableQty: number;
  reorderLevel: number;
  state: string;
}

export interface FloorDashboardData {
  floor: number;
  openTicketsCount: number;
  tickets: FloorTicketSummaryDto[];
  pausedTicketsCount: number;
  storeAlerts: FloorStoreAlertDto[];
}

export interface DesignerQueueSummaryDto {
  orderId: string;
  orderNo: string;
  title: string;
  clientName: string;
  deadline: string;
  priority: string;
  designRevisions: number;
  latestRevisionNotes?: string | null;
}

export interface DesignerDashboardData {
  myQueueCount: number;
  revisionRequestsCount: number;
  queue: DesignerQueueSummaryDto[];
  revisionRequests: DesignerQueueSummaryDto[];
}

async function request(path: string): Promise<Response> {
  const response = await authenticatedFetch(
    new Request(new URL(apiBaseUrl + path, window.location.origin), { method: 'GET' }),
  );
  if (!response.ok) {
    throw await readProblem(response);
  }
  return response;
}

export async function getManagerDashboard(): Promise<ManagerDashboardDto> {
  const response = await request('/api/dashboards/manager');
  return response.json() as Promise<ManagerDashboardDto>;
}

export async function getFloorDashboard(): Promise<FloorDashboardData> {
  const response = await request('/api/dashboards/floor');
  return response.json() as Promise<FloorDashboardData>;
}

export async function getDesignerDashboard(): Promise<DesignerDashboardData> {
  const response = await request('/api/dashboards/designer');
  return response.json() as Promise<DesignerDashboardData>;
}
