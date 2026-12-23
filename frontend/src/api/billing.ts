import { apiBaseUrl } from './client';
import type {
  ChequeEventDto,
  ChequeStatus,
  CreditAuthorizationDto,
  InvoiceDto,
  InvoiceType,
  OrderBillingDto,
  PaymentDto,
  PaymentMethod,
  ReceivableItemDto,
  RefundDecisionDto,
  RefundDecisionType,
} from './contracts';
import { readProblem } from './errors';
import { authenticatedFetch } from './session';

export interface CreateInvoiceInput {
  type: InvoiceType;
  amount: number;
  vatAmount?: number;
  withholdingAmount?: number;
  fiscalReceiptNo: string;
}

export interface RecordPaymentInput {
  amount: number;
  method: PaymentMethod;
  reference: string;
  bankName?: string | null;
  chequeNo?: string | null;
  receivedAt?: string | null;
  attachmentId?: string | null;
}

export interface ReversePaymentInput {
  reason: string;
}

export interface AddChequeEventInput {
  status: ChequeStatus;
  reason?: string | null;
}

export interface AuthorizeCreditInput {
  amount: number;
  dueDate: string;
  note?: string | null;
}

export interface RecordRefundDecisionInput {
  decision: RefundDecisionType;
  reason: string;
  refundPaymentId?: string | null;
}

async function request(path: string, method = 'GET', body?: unknown): Promise<Response> {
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

export async function getOrderBilling(orderId: string): Promise<OrderBillingDto> {
  const response = await request('/api/orders/' + encodeURIComponent(orderId) + '/billing');
  return response.json() as Promise<OrderBillingDto>;
}

export async function createInvoice(orderId: string, body: CreateInvoiceInput): Promise<InvoiceDto> {
  const response = await request(
    '/api/orders/' + encodeURIComponent(orderId) + '/invoices',
    'POST',
    body,
  );
  return response.json() as Promise<InvoiceDto>;
}

export async function recordPayment(orderId: string, body: RecordPaymentInput): Promise<PaymentDto> {
  const response = await request(
    '/api/orders/' + encodeURIComponent(orderId) + '/payments',
    'POST',
    body,
  );
  return response.json() as Promise<PaymentDto>;
}

export async function reversePayment(paymentId: string, body: ReversePaymentInput): Promise<PaymentDto> {
  const response = await request(
    '/api/payments/' + encodeURIComponent(paymentId) + '/reverse',
    'POST',
    body,
  );
  return response.json() as Promise<PaymentDto>;
}

export async function addChequeEvent(paymentId: string, body: AddChequeEventInput): Promise<ChequeEventDto> {
  const response = await request(
    '/api/payments/' + encodeURIComponent(paymentId) + '/cheque-events',
    'POST',
    body,
  );
  return response.json() as Promise<ChequeEventDto>;
}

export async function authorizeCredit(
  orderId: string,
  body: AuthorizeCreditInput,
): Promise<CreditAuthorizationDto> {
  const response = await request(
    '/api/orders/' + encodeURIComponent(orderId) + '/credit',
    'POST',
    body,
  );
  return response.json() as Promise<CreditAuthorizationDto>;
}

export async function recordRefundDecision(
  orderId: string,
  body: RecordRefundDecisionInput,
): Promise<RefundDecisionDto> {
  const response = await request(
    '/api/orders/' + encodeURIComponent(orderId) + '/refund-decision',
    'POST',
    body,
  );
  return response.json() as Promise<RefundDecisionDto>;
}

export async function listReceivables(): Promise<ReceivableItemDto[]> {
  const response = await request('/api/receivables');
  return response.json() as Promise<ReceivableItemDto[]>;
}
