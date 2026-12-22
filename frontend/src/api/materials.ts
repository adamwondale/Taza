import { apiBaseUrl } from './client';
import { readProblem } from './errors';
import { authenticatedFetch } from './session';

export type MaterialSource = 'Taza' | 'Client';
export type MaterialStage = 'Sample' | 'Production';

export interface ClientMaterialReceiptDto {
  id: string;
  materialRequirementId: string;
  qtyReceived: number;
  receivedBy: string;
  receivedByName: string | null;
  receivedAt: string;
  conditionNote: string | null;
}

export interface MaterialRequirementDto {
  id: string;
  orderId: string;
  orderLineId: string | null;
  itemId: string | null;
  itemCode: string | null;
  itemNameEn: string | null;
  itemNameAm: string | null;
  locationId: string | null;
  locationCode: string | null;
  description: string;
  quantity: number;
  unit: string;
  source: MaterialSource;
  stage: MaterialStage;
  reservedQty: number;
  issuedQty: number;
  returnedQty: number;
  receivedQty: number;
  isFullyReceived: boolean;
  receipts: ClientMaterialReceiptDto[];
}

export interface OrderMaterialsDto {
  orderId: string;
  orderNo: string;
  materialStatus: string;
  isLocked: boolean;
  lines: MaterialRequirementDto[];
}

export interface MaterialLineInput {
  id?: string | null;
  orderLineId?: string | null;
  itemId?: string | null;
  description?: string | null;
  quantity: number;
  unit?: string | null;
  source: MaterialSource | 'taza' | 'client';
  stage: MaterialStage | 'sample' | 'production';
}

export interface ReplaceOrderMaterialsInput {
  lines: MaterialLineInput[];
}

export interface RecordClientReceiptInput {
  qtyReceived: number;
  conditionNote?: string | null;
}

export interface AuthorizationPreviewLineDto {
  materialRequirementId: string;
  orderLineId: string | null;
  itemId: string;
  itemCode: string;
  itemNameEn: string;
  itemNameAm: string;
  locationId: string;
  locationCode: string;
  unit: string;
  quantityToDeduct: number;
  onHandQty: number;
  reservedQty: number;
}

export interface AuthorizationPreviewTicketDto {
  orderLineId: string;
  description: string;
  floor: number;
  targetQty: number;
  unit: string;
}

export interface AuthorizationPreviewDto {
  orderId: string;
  orderNo: string;
  materialStatus: string;
  canAuthorize: boolean;
  blockingCodes: string[];
  materialLines: AuthorizationPreviewLineDto[];
  ticketsToCreate: AuthorizationPreviewTicketDto[];
}

export interface MaterialUsageLineDto {
  materialRequirementId: string;
  orderLineId: string | null;
  itemId: string | null;
  itemCode: string | null;
  itemNameEn: string | null;
  itemNameAm: string | null;
  locationId: string | null;
  locationCode: string | null;
  description: string;
  unit: string;
  source: MaterialSource;
  stage: MaterialStage;
  plannedQty: number;
  issuedQty: number;
  returnedQty: number;
  netUsedQty: number;
}

export interface OrderMaterialUsageDto {
  orderId: string;
  orderNo: string;
  lines: MaterialUsageLineDto[];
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

export async function getOrderMaterials(orderId: string): Promise<OrderMaterialsDto> {
  const response = await request('/api/orders/' + encodeURIComponent(orderId) + '/materials');
  return response.json() as Promise<OrderMaterialsDto>;
}

export async function replaceOrderMaterials(
  orderId: string,
  body: ReplaceOrderMaterialsInput,
): Promise<OrderMaterialsDto> {
  const response = await request(
    '/api/orders/' + encodeURIComponent(orderId) + '/materials',
    'PUT',
    body,
  );
  return response.json() as Promise<OrderMaterialsDto>;
}

export async function recordClientMaterialReceipt(
  orderId: string,
  lineId: string,
  body: RecordClientReceiptInput,
): Promise<OrderMaterialsDto> {
  const response = await request(
    '/api/orders/' +
      encodeURIComponent(orderId) +
      '/materials/' +
      encodeURIComponent(lineId) +
      '/receipts',
    'POST',
    body,
  );
  return response.json() as Promise<OrderMaterialsDto>;
}

export async function getAuthorizationPreview(orderId: string): Promise<AuthorizationPreviewDto> {
  const response = await request(
    '/api/orders/' + encodeURIComponent(orderId) + '/authorization-preview',
  );
  return response.json() as Promise<AuthorizationPreviewDto>;
}

export async function getOrderMaterialUsage(orderId: string): Promise<OrderMaterialUsageDto> {
  const response = await request(
    '/api/orders/' + encodeURIComponent(orderId) + '/materials/usage',
  );
  return response.json() as Promise<OrderMaterialUsageDto>;
}
