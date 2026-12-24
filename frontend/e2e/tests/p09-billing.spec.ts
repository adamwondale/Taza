import { expect, test } from '@playwright/test';
import type { APIRequestContext, Page } from '@playwright/test';
import { apiAs, loginAs, logout } from '../support/auth';
import { expectNoHorizontalScroll, expectProblem, resetDb, seed } from '../support/helpers';

const TINY_PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
  'base64',
);

const MONEY_TEXT_REGEX = /\bETB\b|\bBirr\b|\bBr\.?\b|\bብር\b/i;

interface SeedUnpaidOrderResult {
  clientId: string;
  orderId: string;
  orderNo: string;
}

interface SeedReadyOrderResult {
  clientId: string;
  orderId: string;
  orderNo: string;
  itemId: string;
  itemCode: string;
}

interface OrderApiDto {
  id: string;
  orderNo: string;
  clientId: string;
  status: string;
  paymentStatus: string;
  totalAmount?: number;
  rowVersion: number;
  lines: Array<{ id: string; description: string; quantity: number }>;
}

interface OrderBillingApiDto {
  orderId: string;
  orderTotal: number;
  paid: number;
  pending: number;
  balance: number;
  collectable: number;
  paymentStatus: string;
  invoices: Array<{ id: string; type: string; amount: number }>;
  payments: Array<{
    id: string;
    amount: number;
    method: string;
    reference: string;
    currentChequeStatus?: string | null;
    chequeEvents: Array<{ id: string; status: string; reason?: string | null }>;
  }>;
}

function isoDateDaysFromNow(baseIso: string, days: number): string {
  const date = new Date(`${baseIso}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
}

async function getServerToday(request: APIRequestContext): Promise<string> {
  const headers = await apiAs(request, 'sm');
  const res = await request.get('/api/me', { headers });
  expect(res.status()).toBe(200);
  const body = (await res.json()) as { serverToday: string };
  return body.serverToday;
}

async function setClock(request: APIRequestContext, isoDate: string): Promise<void> {
  const res = await request.post('/api/test/clock', { data: { isoDate } });
  expect(res.status()).toBe(200);
}

async function getOrder(request: APIRequestContext, orderId: string, role: 'sm' | 'accountant' | 'fm' = 'sm'): Promise<OrderApiDto> {
  const headers = await apiAs(request, role);
  const res = await request.get(`/api/orders/${orderId}`, { headers });
  expect(res.status()).toBe(200);
  return (await res.json()) as OrderApiDto;
}

async function getBilling(request: APIRequestContext, orderId: string, role: 'sm' | 'accountant' | 'fm' = 'accountant'): Promise<OrderBillingApiDto> {
  const headers = await apiAs(request, role);
  const res = await request.get(`/api/orders/${orderId}/billing`, { headers });
  expect(res.status()).toBe(200);
  return (await res.json()) as OrderBillingApiDto;
}

async function uploadTestProofFile(request: APIRequestContext): Promise<string> {
  const headers = await apiAs(request, 'designer1');
  const res = await request.post('/api/files', {
    headers,
    multipart: {
      file: {
        name: 'proof-p09.png',
        mimeType: 'image/png',
        buffer: TINY_PNG,
      },
    },
  });
  expect(res.status()).toBe(201);
  return ((await res.json()) as { id: string }).id;
}

async function getDesignerUserId(request: APIRequestContext): Promise<string> {
  const headers = await apiAs(request, 'sm');
  const res = await request.get('/api/users?role=Designer&pageSize=10', { headers });
  expect(res.status()).toBe(200);
  const body = (await res.json()) as { items: Array<{ id: string; userName: string }> };
  const designer = body.items.find((u) => u.userName === 'designer1') ?? body.items[0];
  expect(designer).toBeDefined();
  return designer.id;
}

async function createOrderApi(
  request: APIRequestContext,
  options: {
    clientId: string;
    title: string;
    paymentTerms: 'deposit' | 'fullUpfront' | 'onDelivery' | 'credit';
    depositPercent?: number;
    depositGate?: 'beforeDesign' | 'beforeProduction';
    unitPrice?: number;
    quantity?: number;
    sampleRequired?: boolean;
  },
): Promise<OrderApiDto> {
  const smHeaders = await apiAs(request, 'sm');
  const today = await getServerToday(request);
  const deadline = isoDateDaysFromNow(today, 10);

  const createRes = await request.post('/api/orders', {
    headers: smHeaders,
    data: {
      clientId: options.clientId,
      title: options.title,
      specifications: { description: options.title },
      deadline,
      priority: 'normal',
      paymentTerms: options.paymentTerms,
      depositPercent: options.depositPercent ?? 50,
      depositGate: options.depositGate ?? 'beforeProduction',
      sampleRequired: options.sampleRequired ?? true,
      discount: 0,
      lines: [
        {
          kind: 'print',
          description: options.title,
          quantity: options.quantity ?? 100,
          unit: 'piece',
          unitPrice: options.unitPrice ?? 500,
        },
      ],
    },
  });
  expect(createRes.status()).toBe(201);
  return (await createRes.json()) as OrderApiDto;
}

async function advanceOrderToSampleApproved(
  request: APIRequestContext,
  orderId: string,
): Promise<OrderApiDto> {
  const smHeaders = await apiAs(request, 'sm');
  const designerHeaders = await apiAs(request, 'designer1');
  const designerId = await getDesignerUserId(request);
  const fileId = await uploadTestProofFile(request);

  let order = await getOrder(request, orderId, 'sm');

  // Start design
  let res = await request.post(`/api/orders/${orderId}/actions/start-design`, {
    headers: smHeaders,
    data: { designerId, rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as OrderApiDto;

  // Upload proof
  res = await request.post(`/api/orders/${orderId}/actions/upload-proof`, {
    headers: designerHeaders,
    data: { fileIds: [fileId], rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as OrderApiDto;

  // Share proof
  res = await request.post(`/api/orders/${orderId}/actions/mark-proof-shared`, {
    headers: smHeaders,
    data: { channel: 'telegram', clientContact: '0911000001', rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as OrderApiDto;

  // Log design decision approved
  res = await request.post(`/api/orders/${orderId}/actions/log-design-decision`, {
    headers: smHeaders,
    data: { decision: 'approved', notes: 'Approved', rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as OrderApiDto;

  // Mark sample ready via ticket API (printlead) -> presented -> approved
  const printLeadHeaders = await apiAs(request, 'printlead');
  const ticketsRes = await request.get('/api/tickets', { headers: printLeadHeaders });
  expect(ticketsRes.status()).toBe(200);
  const tickets = (await ticketsRes.json()) as Array<{ id: string; orderId: string; type: string; status: string }>;
  const sampleTicket = tickets.find((t) => t.orderId === orderId && t.type === 'sample');
  expect(sampleTicket).toBeDefined();

  const startTicketRes = await request.post(`/api/tickets/${sampleTicket!.id}/status`, {
    headers: printLeadHeaders,
    data: { status: 'inProgress' },
  });
  expect(startTicketRes.status()).toBe(200);

  const readyTicketRes = await request.post(`/api/tickets/${sampleTicket!.id}/mark-sample-ready`, {
    headers: printLeadHeaders,
    data: { photoFileIds: [fileId] },
  });
  expect(readyTicketRes.status()).toBe(200);
  order = await getOrder(request, orderId, 'sm');

  res = await request.post(`/api/orders/${orderId}/actions/mark-sample-presented`, {
    headers: smHeaders,
    data: { notes: 'Presented', rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as OrderApiDto;

  res = await request.post(`/api/orders/${orderId}/actions/log-sample-decision`, {
    headers: smHeaders,
    data: { decision: 'approved', notes: 'Sample OK', rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  return (await res.json()) as OrderApiDto;
}

async function openBillingTab(page: Page, orderId: string) {
  await page.goto(`/orders/${orderId}`);
  const tab = page.getByTestId('tab-billing');
  await expect(tab).toBeVisible();
  await tab.click();
  await expect(page.getByTestId('order-balance')).toBeVisible();
}

async function selectDropdownOption(page: Page, triggerTestId: string, optionText: RegExp | string) {
  await page.getByTestId(triggerTestId).click();
  const dropdown = page.locator('.ant-select-dropdown:visible').last();
  await dropdown.getByText(optionText, { exact: typeof optionText === 'string' }).click();
}

async function recordPaymentUi(
  page: Page,
  options: { method: RegExp | string; amount: string; reference: string },
) {
  await page.getByTestId('payment-create').click();
  await expect(page.getByTestId('payment-amount')).toBeVisible();
  await selectDropdownOption(page, 'payment-method', options.method);
  await page.getByTestId('payment-amount').fill(options.amount);
  await page.getByTestId('payment-reference').fill(options.reference);
  const sheet = page.locator('.ant-modal-content:visible, .ant-drawer-content:visible').last();
  await sheet.getByRole('button', { name: /record payment|ክፍያ መዝግብ/i }).click();
}

test.describe('P09 Billing and Payments', () => {
  test.beforeEach(async ({ request }) => {
    await resetDb(request);
  });

  test('E2E-09-01 AT-09 unpaid deposit blocks mass production @P09', async ({ request }) => {
    const seeded = (await seed(request, 'order-sample-approved-ready')) as unknown as SeedReadyOrderResult;
    const smHeaders = await apiAs(request, 'sm');
    const accHeaders = await apiAs(request, 'accountant');

    // Create a fresh deposit-50% BeforeProduction order that is SampleApproved with client-supplied materials
    const order = await createOrderApi(request, {
      clientId: seeded.clientId,
      title: 'Deposit Gate Mass Prod Test',
      paymentTerms: 'deposit',
      depositPercent: 50,
      depositGate: 'beforeProduction',
      unitPrice: 500,
      quantity: 100, // total 50,000
    });

    await advanceOrderToSampleApproved(request, order.id);

    // Define client-supplied material and mark received so material gate is Ready
    const matRes = await request.put(`/api/orders/${order.id}/materials`, {
      headers: smHeaders,
      data: {
        lines: [
          {
            orderLineId: order.lines[0].id,
            description: 'Client supplied paper',
            quantity: 10,
            unit: 'pack',
            source: 'client',
            stage: 'production',
          },
        ],
      },
    });
    expect(matRes.status()).toBe(200);
    const matBody = (await matRes.json()) as { lines: Array<{ id: string }> };
    const rcptRes = await request.post(`/api/orders/${order.id}/materials/${matBody.lines[0].id}/receipts`, {
      headers: smHeaders,
      data: { qtyReceived: 10, conditionNote: 'Good' },
    });
    expect(rcptRes.status()).toBe(200);

    // Attempt authorize mass production without deposit -> ORDER_DEPOSIT_NOT_RECEIVED
    let current = await getOrder(request, order.id, 'sm');
    const blockedRes = await request.post(`/api/orders/${order.id}/actions/authorize-mass-production`, {
      headers: smHeaders,
      data: { rowVersion: current.rowVersion },
    });
    await expectProblem(blockedRes, 409, 'ORDER_DEPOSIT_NOT_RECEIVED');

    // Accountant records 50% cash deposit (25,000)
    const payRes = await request.post(`/api/orders/${order.id}/payments`, {
      headers: accHeaders,
      data: { amount: 25000, method: 'cash', reference: 'DEP-AT09' },
    });
    expect(payRes.status()).toBe(200);

    // SM authorizes mass production -> succeeds
    current = await getOrder(request, order.id, 'sm');
    const okRes = await request.post(`/api/orders/${order.id}/actions/authorize-mass-production`, {
      headers: smHeaders,
      data: { rowVersion: current.rowVersion },
    });
    expect(okRes.status()).toBe(200);
    expect(((await okRes.json()) as OrderApiDto).status).toBe('massProductionActive');
  });

  test('E2E-09-02 deposit before design now works end to end @P09', async ({ request }) => {
    const clientSeed = (await seed(request, 'client-basic')) as { clientId: string };
    const smHeaders = await apiAs(request, 'sm');
    const accHeaders = await apiAs(request, 'accountant');
    const designerId = await getDesignerUserId(request);

    const order = await createOrderApi(request, {
      clientId: clientSeed.clientId,
      title: 'Deposit Before Design Test',
      paymentTerms: 'deposit',
      depositPercent: 50,
      depositGate: 'beforeDesign',
      unitPrice: 200,
      quantity: 100, // total 20,000 -> deposit 10,000
    });

    // Without deposit -> blocked
    const blocked = await request.post(`/api/orders/${order.id}/actions/start-design`, {
      headers: smHeaders,
      data: { designerId, rowVersion: order.rowVersion },
    });
    await expectProblem(blocked, 409, 'ORDER_DEPOSIT_NOT_RECEIVED');

    // Accountant records 10,000 deposit
    const payRes = await request.post(`/api/orders/${order.id}/payments`, {
      headers: accHeaders,
      data: { amount: 10000, method: 'cash', reference: 'DEP-DESIGN' },
    });
    expect(payRes.status()).toBe(200);

    // SM starts design -> succeeds
    const current = await getOrder(request, order.id, 'sm');
    const ok = await request.post(`/api/orders/${order.id}/actions/start-design`, {
      headers: smHeaders,
      data: { designerId, rowVersion: current.rowVersion },
    });
    expect(ok.status()).toBe(200);
    expect(((await ok.json()) as OrderApiDto).status).toBe('designInProgress');
  });

  test('E2E-09-03 full payment makes order ready for delivery @P09', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-production-completed-unpaid')) as unknown as SeedUnpaidOrderResult;

    await loginAs(page, 'accountant');
    await openBillingTab(page, seeded.orderId);

    // Create final invoice
    await page.getByTestId('invoice-create').click();
    const invSheet = page.locator('.ant-modal-content:visible, .ant-drawer-content:visible').last();
    await invSheet.locator('input[inputmode="decimal"]').nth(0).fill('25000');
    await invSheet.locator('input:not([type="search"]):not([inputmode="decimal"])').last().fill('FS-FIN-001');
    await invSheet.getByRole('button', { name: /create invoice|ደረሰኝ ፍጠር/i }).click();
    await expect(invSheet).toBeHidden();

    // Record 25,000 bank transfer FT123
    await recordPaymentUi(page, { method: /bank transfer|የባንክ ዝውውር/i, amount: '25000', reference: 'FT123' });

    await expect(page.getByTestId('order-status-badge')).toContainText(/ready for delivery/i);
    await expect(page.getByTestId('order-balance')).toContainText(/0\.00/);
    await expectNoHorizontalScroll(page);
  });

  test('E2E-09-04 AT-11 cheque counts only when cleared @P09', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-production-completed-unpaid')) as unknown as SeedUnpaidOrderResult;

    await loginAs(page, 'accountant');
    await openBillingTab(page, seeded.orderId);

    // Record cheque 25,000
    await recordPaymentUi(page, { method: /cheque|ቼክ/i, amount: '25000', reference: 'CHQ-1001' });

    await expect(page.getByTestId('order-status-badge')).toContainText(/production completed/i);
    await expect(page.getByTestId('order-balance')).toContainText(/25,000/);
    await expect(page.getByTestId('order-pending-cheques')).toContainText(/25,000/);

    // Mark Deposited -> still Production completed
    await page.getByTestId('cheque-status').click();
    const depSheet = page.locator('.ant-modal-content:visible, .ant-drawer-content:visible').last();
    await depSheet.getByRole('button', { name: /save|አስቀምጥ/i }).click();
    await expect(depSheet).toBeHidden();

    await expect(page.getByTestId('order-status-badge')).toContainText(/production completed/i);

    // Mark Cleared -> Ready for delivery
    await page.getByTestId('cheque-status').click();
    const clrSheet = page.locator('.ant-modal-content:visible, .ant-drawer-content:visible').last();
    await clrSheet.locator('.ant-select').click();
    await page.locator('.ant-select-dropdown:visible').last().getByText(/cleared|ተወራርዷል/i).click();
    await clrSheet.getByRole('button', { name: /save|አስቀምጥ/i }).click();
    await expect(clrSheet).toBeHidden();

    await expect(page.getByTestId('order-status-badge')).toContainText(/ready for delivery/i);
    const history = page.getByTestId('cheque-history');
    await expect(history).toContainText(/received/i);
    await expect(history).toContainText(/deposited/i);
    await expect(history).toContainText(/cleared/i);
  });

  test('E2E-09-05 bounced cheque reopens balance and alerts @P09', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-production-completed-unpaid')) as unknown as SeedUnpaidOrderResult;
    const accHeaders = await apiAs(request, 'accountant');

    // Create cheque payment and mark Deposited via API
    const payRes = await request.post(`/api/orders/${seeded.orderId}/payments`, {
      headers: accHeaders,
      data: { amount: 25000, method: 'cheque', reference: 'CHQ-BOUNCE', chequeNo: 'CHQ-BOUNCE' },
    });
    expect(payRes.status()).toBe(200);
    const billingBody = (await payRes.json()) as OrderBillingApiDto;
    const payment = billingBody.payments.find((p) => p.reference === 'CHQ-BOUNCE');
    expect(payment).toBeDefined();
    const depRes = await request.post(`/api/payments/${payment!.id}/cheque-events`, {
      headers: accHeaders,
      data: { status: 'deposited' },
    });
    expect(depRes.status()).toBe(200);

    await loginAs(page, 'accountant');
    await openBillingTab(page, seeded.orderId);

    // Open cheque status dialog and select Bounced
    await page.getByTestId('cheque-status').click();
    const sheet = page.locator('.ant-modal-content:visible, .ant-drawer-content:visible').last();
    await sheet.locator('.ant-select').click();
    await page.locator('.ant-select-dropdown:visible').last().getByText(/bounced|ተመልሷል/i).click();

    // Empty reason -> validation error
    await sheet.getByRole('button', { name: /save|አስቀምጥ/i }).click();
    await expect(sheet).toContainText(/reason is required|ምክንያት ያስፈልጋል/i);

    // Valid reason -> succeeds
    await page.getByTestId('cheque-bounce-reason').fill('Insufficient funds');
    await sheet.getByRole('button', { name: /save|አስቀምጥ/i }).click();
    await expect(sheet).toBeHidden();

    await expect(page.getByTestId('order-balance')).toContainText(/25,000/);
    await expect(page.getByTestId('order-pending-cheques')).toContainText(/0\.00/);

    // Verify both accountant and sm received "Cheque bounced" notification
    const smHeaders = await apiAs(request, 'sm');
    const accNotifsRes = await request.get('/api/notifications', { headers: accHeaders });
    const smNotifsRes = await request.get('/api/notifications', { headers: smHeaders });
    expect(accNotifsRes.status()).toBe(200);
    expect(smNotifsRes.status()).toBe(200);
    const accNotifsText = JSON.stringify(await accNotifsRes.json());
    const smNotifsText = JSON.stringify(await smNotifsRes.json());
    expect(accNotifsText).toMatch(/Cheque bounced/i);
    expect(smNotifsText).toMatch(/Cheque bounced/i);
  });

  test('E2E-09-06 AT-10 credit allows delivery and lists receivable @P09', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-production-completed-unpaid')) as unknown as SeedUnpaidOrderResult;
    const today = await getServerToday(request);
    const dueDate = isoDateDaysFromNow(today, 30);

    await loginAs(page, 'sm');
    await openBillingTab(page, seeded.orderId);

    await page.getByTestId('action-authorize-credit').click();
    const sheet = page.locator('.ant-modal-content:visible, .ant-drawer-content:visible').last();
    await page.getByTestId('credit-due-date').fill(dueDate);
    await sheet.getByRole('button', { name: /authorize credit|ብድር ፍቀድ/i }).click();
    await expect(sheet).toBeHidden();

    await expect(page.getByTestId('order-status-badge')).toContainText(/ready for delivery/i);

    await page.goto('/receivables');
    await expect(page.getByTestId('receivables-list')).toContainText(seeded.orderNo);

    // Advance clock +31 days -> re-login (old JWT expired after 31 days) -> Overdue tag appears
    try {
      await setClock(request, isoDateDaysFromNow(today, 31));
      await loginAs(page, 'sm');
      await page.goto('/receivables');
      await expect(page.getByTestId('receivables-list')).toContainText(/overdue/i);
    } finally {
      await setClock(request, today);
    }
  });

  test('E2E-09-07 payments cannot be edited, only reversed @P09 @api', async ({ request }) => {
    const seeded = (await seed(request, 'order-production-completed-unpaid')) as unknown as SeedUnpaidOrderResult;
    const accHeaders = await apiAs(request, 'accountant');

    const billingBefore = await getBilling(request, seeded.orderId);
    const paymentId = billingBefore.payments[0].id;

    // PATCH & DELETE must return 405 Method Not Allowed (or 409 PAYMENT_IMMUTABLE)
    const patchRes = await request.patch(`/api/payments/${paymentId}`, {
      headers: accHeaders,
      data: { amount: 1 },
    });
    expect([405, 409]).toContain(patchRes.status());

    const deleteRes = await request.delete(`/api/payments/${paymentId}`, {
      headers: accHeaders,
    });
    expect([405, 409]).toContain(deleteRes.status());

    // Reverse with reason -> balance increases from 25,000 to 50,000
    const revRes = await request.post(`/api/payments/${paymentId}/reverse`, {
      headers: accHeaders,
      data: { reason: 'Wrong receipt entry' },
    });
    expect(revRes.status()).toBe(200);

    const billingAfter = await getBilling(request, seeded.orderId);
    expect(billingAfter.balance).toBe(50000);
  });

  test('E2E-09-08 final invoice locked before completion @P09', async ({ request }) => {
    const seeded = (await seed(request, 'order-sample-approved-ready')) as unknown as SeedReadyOrderResult;
    const accHeaders = await apiAs(request, 'accountant');

    const res = await request.post(`/api/orders/${seeded.orderId}/invoices`, {
      headers: accHeaders,
      data: {
        type: 'final',
        amount: 1000,
        vatAmount: 0,
        withholdingAmount: 0,
        fiscalReceiptNo: 'FS-LOCKED',
      },
    });
    await expectProblem(res, 409, 'PAYMENT_FINAL_INVOICE_LOCKED');
  });

  test('E2E-09-09 AT-12 floor operator never sees money @P09 @floor', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-production-completed-unpaid')) as unknown as SeedUnpaidOrderResult;

    // API checks for printop
    const printHeaders = await apiAs(request, 'printop');
    const paymentsRes = await request.get(`/api/orders/${seeded.orderId}/payments`, { headers: printHeaders });
    expect(paymentsRes.status()).toBe(403);

    const billingRes = await request.get(`/api/orders/${seeded.orderId}/billing`, { headers: printHeaders });
    expect(billingRes.status()).toBe(403);

    const orderRes = await request.get(`/api/orders/${seeded.orderId}`, { headers: printHeaders });
    if (orderRes.status() === 200) {
      const orderJson = JSON.stringify(await orderRes.json());
      expect(orderJson).not.toMatch(/"totalAmount"|"subtotal"|"discount"|"unitPrice"|"lineTotal"/);
    }

    // UI checks for printop
    await loginAs(page, 'printop');
    await page.goto('/floor');
    await expect(page.locator('body')).not.toContainText(MONEY_TEXT_REGEX);
    await expect(page.getByTestId('nav-item-receivables')).toHaveCount(0);
    await logout(page);

    // UI checks for designer1
    await loginAs(page, 'designer1');
    await page.goto('/design-queue');
    await expect(page.locator('body')).not.toContainText(MONEY_TEXT_REGEX);
    await expect(page.getByTestId('nav-item-receivables')).toHaveCount(0);
  });

  test('E2E-09-10 cancelled order with deposit needs refund decision @P09', async ({ page, request }) => {
    const clientSeed = (await seed(request, 'client-basic')) as { clientId: string };
    const smHeaders = await apiAs(request, 'sm');
    const accHeaders = await apiAs(request, 'accountant');

    const order = await createOrderApi(request, {
      clientId: clientSeed.clientId,
      title: 'Cancelled Deposit Refund Test',
      paymentTerms: 'deposit',
      depositPercent: 50,
      depositGate: 'beforeDesign',
      unitPrice: 200,
      quantity: 50, // total 10,000
    });

    // Record deposit 5,000
    const payRes = await request.post(`/api/orders/${order.id}/payments`, {
      headers: accHeaders,
      data: { amount: 5000, method: 'cash', reference: 'DEP-CANCEL' },
    });
    expect(payRes.status()).toBe(200);

    // SM cancels order
    const current = await getOrder(request, order.id, 'sm');
    const cancelRes = await request.post(`/api/orders/${order.id}/actions/cancel`, {
      headers: smHeaders,
      data: { reason: 'Client withdrew', rowVersion: current.rowVersion },
    });
    expect(cancelRes.status()).toBe(200);

    await loginAs(page, 'accountant');
    await openBillingTab(page, order.id);

    await expect(page.getByTestId('payment-status-badge')).toContainText(/refund due/i);
    await page.getByTestId('refund-decision').click();
    const sheet = page.locator('.ant-modal-content:visible, .ant-drawer-content:visible').last();
    await sheet.locator('textarea').fill('Refunding deposit via cash voucher');
    await sheet.getByRole('button', { name: /save|አስቀምጥ/i }).click();
    await expect(sheet).toBeHidden();

    await expect(page.getByTestId('payment-status-badge')).not.toContainText(/refund due/i);
  });

  test('E2E-09-11 client page shows balances @P09', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-production-completed-unpaid')) as unknown as SeedUnpaidOrderResult;
    const accHeaders = await apiAs(request, 'accountant');

    // Pay remaining 25,000 so billed 50,000, paid 50,000, outstanding 0
    const invRes = await request.post(`/api/orders/${seeded.orderId}/invoices`, {
      headers: accHeaders,
      data: { type: 'final', amount: 25000, vatAmount: 0, withholdingAmount: 0, fiscalReceiptNo: 'FS-0911' },
    });
    expect(invRes.status()).toBe(200);
    const payRes = await request.post(`/api/orders/${seeded.orderId}/payments`, {
      headers: accHeaders,
      data: { amount: 25000, method: 'bankTransfer', reference: 'FT-0911' },
    });
    expect(payRes.status()).toBe(200);

    await loginAs(page, 'accountant');
    await page.goto(`/clients/${seeded.clientId}`);
    await expect(page.getByTestId('client-billed')).toContainText(/50,000/);
    await expect(page.getByTestId('client-paid')).toContainText(/50,000/);
    await expect(page.getByTestId('client-outstanding')).toContainText(/0\.00/);
  });

  test('E2E-09-12 billing tab usable on phones for accountant @P09', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-production-completed-unpaid')) as unknown as SeedUnpaidOrderResult;
    const viewport = page.viewportSize();

    await loginAs(page, 'accountant');
    await openBillingTab(page, seeded.orderId);
    await expectNoHorizontalScroll(page);

    await page.getByTestId('payment-create').click();
    await expect(page.getByTestId('payment-amount')).toBeVisible();

    if (viewport && viewport.width < 768) {
      await expect(page.locator('.ant-drawer-bottom.ant-drawer-open')).toBeVisible();
    }

    await expectNoHorizontalScroll(page);
    await page.getByTestId('payment-amount').fill('5000');
    await page.getByTestId('payment-reference').fill('MOB-CASH-1');
    const sheet = page.locator('.ant-modal-content:visible, .ant-drawer-content:visible').last();
    await sheet.getByRole('button', { name: /record payment|ክፍያ መዝግብ/i }).click();
    await expect(sheet).toBeHidden();
    await expect(page.getByTestId('order-balance')).toContainText(/20,000/);
    await expectNoHorizontalScroll(page);
  });

  test('E2E-09-13 pending cheque blocks double collection @P09', async ({ request }) => {
    const seeded = (await seed(request, 'order-production-completed-unpaid')) as unknown as SeedUnpaidOrderResult;
    const accHeaders = await apiAs(request, 'accountant');

    const chqRes = await request.post(`/api/orders/${seeded.orderId}/payments`, {
      headers: accHeaders,
      data: { amount: 25000, method: 'cheque', reference: 'CHQ-DBL', chequeNo: 'CHQ-DBL' },
    });
    expect(chqRes.status()).toBe(200);

    const cashRes = await request.post(`/api/orders/${seeded.orderId}/payments`, {
      headers: accHeaders,
      data: { amount: 25000, method: 'cash', reference: 'CASH-DBL' },
    });
    await expectProblem(cashRes, 409, 'PAYMENT_EXCEEDS_BALANCE');

    const billing = await getBilling(request, seeded.orderId);
    expect(billing.pending).toBe(25000);
  });

  test('E2E-09-14 credit over client limit is refused @P09', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-production-completed-unpaid')) as unknown as SeedUnpaidOrderResult;
    const smHeaders = await apiAs(request, 'sm');
    const today = await getServerToday(request);

    // Fetch existing client and set CreditLimit = 30,000
    const getClientRes = await request.get(`/api/clients/${seeded.clientId}`, { headers: smHeaders });
    expect(getClientRes.status()).toBe(200);
    const client = (await getClientRes.json()) as {
      name: string;
      type: string;
      phones: string[];
    };
    const updRes = await request.patch(`/api/clients/${seeded.clientId}`, {
      headers: smHeaders,
      data: {
        name: client.name,
        type: client.type,
        phones: client.phones,
        creditLimit: 30000,
      },
    });
    expect(updRes.status()).toBe(200);

    // Reverse deposit payment? No, balance is 25,000. Reverse deposit so balance = 50,000.
    const accHeaders = await apiAs(request, 'accountant');
    const billingBefore = await getBilling(request, seeded.orderId);
    const revRes = await request.post(`/api/payments/${billingBefore.payments[0].id}/reverse`, {
      headers: accHeaders,
      data: { reason: 'Reset for credit limit test' },
    });
    expect(revRes.status()).toBe(200);

    // Credit 40,000 exceeds limit 30,000
    const overRes = await request.post(`/api/orders/${seeded.orderId}/credit`, {
      headers: smHeaders,
      data: { amount: 40000, dueDate: isoDateDaysFromNow(today, 30), note: 'Over limit' },
    });
    await expectProblem(overRes, 409, 'PAYMENT_CREDIT_LIMIT_EXCEEDED');

    // Credit 25,000 succeeds
    const okRes = await request.post(`/api/orders/${seeded.orderId}/credit`, {
      headers: smHeaders,
      data: { amount: 25000, dueDate: isoDateDaysFromNow(today, 30), note: 'Within limit' },
    });
    expect(okRes.status()).toBe(200);

    await loginAs(page, 'accountant');
    await page.goto(`/clients/${seeded.clientId}`);
    const exposure = page.getByTestId('client-credit-exposure');
    await expect(exposure).toContainText(/25,000|50,000/);
    await expect(exposure).toContainText(/30,000/);
  });

  test('E2E-09-15 invoices cannot exceed order total or repeat final @P09 @api', async ({ request }) => {
    const seeded = (await seed(request, 'order-production-completed-unpaid')) as unknown as SeedUnpaidOrderResult;
    const accHeaders = await apiAs(request, 'accountant');

    // First final invoice for 25,000 succeeds (deposit 25,000 + final 25,000 = 50,000)
    const first = await request.post(`/api/orders/${seeded.orderId}/invoices`, {
      headers: accHeaders,
      data: { type: 'final', amount: 25000, vatAmount: 0, withholdingAmount: 0, fiscalReceiptNo: 'FS-1' },
    });
    expect(first.status()).toBe(200);

    // Second final invoice -> PAYMENT_FINAL_INVOICE_EXISTS
    const second = await request.post(`/api/orders/${seeded.orderId}/invoices`, {
      headers: accHeaders,
      data: { type: 'final', amount: 100, vatAmount: 0, withholdingAmount: 0, fiscalReceiptNo: 'FS-2' },
    });
    await expectProblem(second, 409, 'PAYMENT_FINAL_INVOICE_EXISTS');

    // Another deposit invoice exceeding remaining total (already 50,000) -> PAYMENT_INVOICE_TOTAL_EXCEEDED
    const excess = await request.post(`/api/orders/${seeded.orderId}/invoices`, {
      headers: accHeaders,
      data: { type: 'deposit', amount: 100, vatAmount: 0, withholdingAmount: 0, fiscalReceiptNo: 'FS-3' },
    });
    await expectProblem(excess, 409, 'PAYMENT_INVOICE_TOTAL_EXCEEDED');
  });

  test('E2E-09-16 fullUpfront order paid before production goes to delivered and closed @P09', async ({ request }) => {
    const clientSeed = (await seed(request, 'client-basic')) as { clientId: string };
    const smHeaders = await apiAs(request, 'sm');
    const fmHeaders = await apiAs(request, 'fm');
    const accHeaders = await apiAs(request, 'accountant');
    const printLeadHeaders = await apiAs(request, 'printlead');

    const order = await createOrderApi(request, {
      clientId: clientSeed.clientId,
      title: 'Full Upfront Auto-Ready Test',
      paymentTerms: 'fullUpfront',
      depositGate: 'beforeDesign',
      unitPrice: 200,
      quantity: 100, // total 20,000
      sampleRequired: true,
    });

    // Accountant records full upfront payment BEFORE production starts.
    const payRes = await request.post(`/api/orders/${order.id}/payments`, {
      headers: accHeaders,
      data: { amount: 20000, method: 'cash', reference: 'FULL-UPFRONT-1' },
    });
    expect(payRes.status()).toBe(200);

    // Advance order through design approval and skip sample.
    await advanceOrderToSampleApproved(request, order.id);

    // Set client-supplied material and mark received so authorization is unblocked.
    const matRes = await request.put(`/api/orders/${order.id}/materials`, {
      headers: smHeaders,
      data: {
        lines: [
          {
            orderLineId: order.lines[0].id,
            description: 'Client supplied paper',
            quantity: 10,
            unit: 'pack',
            source: 'client',
            stage: 'production',
          },
        ],
      },
    });
    expect(matRes.status()).toBe(200);
    const matBody = (await matRes.json()) as { lines: Array<{ id: string }> };
    const rcptRes = await request.post(`/api/orders/${order.id}/materials/${matBody.lines[0].id}/receipts`, {
      headers: smHeaders,
      data: { qtyReceived: 10, conditionNote: 'Good' },
    });
    expect(rcptRes.status()).toBe(200);

    const readyToAuth = await getOrder(request, order.id, 'sm');
    const authRes = await request.post(`/api/orders/${order.id}/actions/authorize-mass-production`, {
      headers: smHeaders,
      data: { rowVersion: readyToAuth.rowVersion },
    });
    expect(authRes.status()).toBe(200);

    const ticketsRes = await request.get(`/api/tickets?orderId=${order.id}`, { headers: printLeadHeaders });
    expect(ticketsRes.status()).toBe(200);
    const tickets = (await ticketsRes.json()) as { items?: Array<{ id: string; type: string; status: string }>; } | Array<{ id: string; type: string; status: string }>;
    const ticketList = Array.isArray(tickets) ? tickets : (tickets.items ?? []);
    const massTicket = ticketList.find((t) => t.type.toLowerCase() === 'mass');
    expect(massTicket).toBeDefined();

    const startRes = await request.post(`/api/tickets/${massTicket!.id}/status`, {
      headers: printLeadHeaders,
      data: { status: 'inProgress' },
    });
    expect(startRes.status()).toBe(200);

    const outRes = await request.post(`/api/tickets/${massTicket!.id}/outputs`, {
      headers: printLeadHeaders,
      data: { goodQty: 100, wasteQty: 0 },
    });
    expect(outRes.status()).toBe(200);

    const completeRes = await request.post(`/api/tickets/${massTicket!.id}/complete`, {
      headers: printLeadHeaders,
      data: { extraIssued: [], returned: [] },
    });
    expect(completeRes.status()).toBe(200);

    // Must auto-advance straight to readyForDelivery (not stay stuck in productionCompleted).
    const afterComplete = await getOrder(request, order.id, 'fm');
    expect(afterComplete.status).toBe('readyForDelivery');
    expect(afterComplete.paymentStatus).toBe('paid');

    const lineId = afterComplete.lines[0]!.id;
    const deliveryRes = await request.post(`/api/orders/${order.id}/actions/record-delivery`, {
      headers: fmHeaders,
      data: {
        receiverName: 'Abebe Bekele',
        receiverPhone: '0911223344',
        lines: [{ orderLineId: lineId, quantity: 100 }],
        rowVersion: afterComplete.rowVersion,
      },
    });
    expect(deliveryRes.status()).toBe(200);

    const closed = await getOrder(request, order.id, 'fm');
    expect(closed.status).toBe('deliveredAndClosed');
  });
});
