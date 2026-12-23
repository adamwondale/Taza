import { expect, test } from '@playwright/test';
import type { APIRequestContext, Locator, Page } from '@playwright/test';
import { apiAs, loginAs, logout } from '../support/auth';
import { expectNoHorizontalScroll, expectProblem, openNav, resetDb, seed } from '../support/helpers';

const TINY_PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
  'base64',
);

interface SeedReadyForDeliveryResult {
  clientId: string;
  orderId: string;
  orderNo: string;
}

interface SeedSampleApprovedReadyResult {
  clientId: string;
  orderId: string;
  orderNo: string;
  itemId: string;
  itemCode: string;
}

interface OrderLineApiDto {
  id: string;
  lineNo: number;
  kind: string;
  description: string;
  quantity: number;
  unit: string;
  deliveredQty?: number;
}

interface OrderApiDto {
  id: string;
  orderNo: string;
  clientId: string;
  status: string;
  paymentStatus: string;
  materialStatus: string;
  totalAmount?: number;
  rowVersion: number;
  lines: OrderLineApiDto[];
}

interface OrderBillingApiDto {
  orderId: string;
  orderTotal: number;
  paid: number;
  pending: number;
  balance: number;
  collectable: number;
  paymentStatus: string;
}

interface TicketApiDto {
  id: string;
  orderId: string;
  type: 'sample' | 'mass';
  floor: number;
  status: string;
  rowVersion: number;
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
  return ((await res.json()) as { serverToday: string }).serverToday;
}

async function getOrder(
  request: APIRequestContext,
  orderId: string,
  role: 'sm' | 'fm' | 'accountant' = 'sm',
): Promise<OrderApiDto> {
  const headers = await apiAs(request, role);
  const res = await request.get(`/api/orders/${orderId}`, { headers });
  expect(res.status()).toBe(200);
  return (await res.json()) as OrderApiDto;
}

async function getBilling(
  request: APIRequestContext,
  orderId: string,
  role: 'sm' | 'accountant' = 'accountant',
): Promise<OrderBillingApiDto> {
  const headers = await apiAs(request, role);
  const res = await request.get(`/api/orders/${orderId}/billing`, { headers });
  expect(res.status()).toBe(200);
  return (await res.json()) as OrderBillingApiDto;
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

async function uploadTestProofFile(request: APIRequestContext): Promise<string> {
  const headers = await apiAs(request, 'designer1');
  const res = await request.post('/api/files', {
    headers,
    multipart: {
      file: {
        name: 'proof-p10.png',
        mimeType: 'image/png',
        buffer: TINY_PNG,
      },
    },
  });
  expect(res.status()).toBe(201);
  return ((await res.json()) as { id: string }).id;
}

async function getStockBalance(request: APIRequestContext, itemCode: string, locationCode = 'STORE_2F') {
  const headers = await apiAs(request, 'sm');
  const res = await request.get(`/api/stock?itemCode=${encodeURIComponent(itemCode)}`, { headers });
  expect(res.status()).toBe(200);
  const rows = (await res.json()) as Array<{
    itemCode: string;
    locationCode: string;
    onHand: number;
    reserved: number;
    available: number;
  }>;
  const match = rows.find((r) => r.itemCode === itemCode && r.locationCode === locationCode);
  expect(match).toBeDefined();
  return match!;
}

async function selectDropdownOption(page: Page, trigger: Locator, optionText: string | RegExp) {
  await trigger.click();
  const dropdown = page.locator('.ant-select-dropdown:visible').last();
  await expect(dropdown).toBeVisible();
  await dropdown.locator('.ant-select-item-option').filter({ hasText: optionText }).first().click();
}

async function selectRoleOption(page: Page, testId: string, optionName: string) {
  await page.getByTestId(testId).click();
  await page.getByRole('option', { name: optionName, exact: true }).last().click();
}

async function advanceOrderToReadyForDelivery(
  request: APIRequestContext,
  options: {
    clientId: string;
    title: string;
    paymentTerms: 'onDelivery' | 'credit';
    lines: Array<{
      kind: 'print' | 'garment' | 'service';
      description: string;
      quantity: number;
      unit: string;
      unitPrice: number;
      sizeBreakdown?: Record<string, number>;
    }>;
  },
): Promise<OrderApiDto> {
  const smHeaders = await apiAs(request, 'sm');
  const designerHeaders = await apiAs(request, 'designer1');
  const accountantHeaders = await apiAs(request, 'accountant');
  const printLeadHeaders = await apiAs(request, 'printlead');
  const garmentLeadHeaders = await apiAs(request, 'garmentlead');

  const today = await getServerToday(request);
  const designerId = await getDesignerUserId(request);
  const fileId = await uploadTestProofFile(request);

  // Create order
  const createRes = await request.post('/api/orders', {
    headers: smHeaders,
    data: {
      clientId: options.clientId,
      title: options.title,
      specifications: { description: options.title },
      deadline: isoDateDaysFromNow(today, 10),
      priority: 'normal',
      paymentTerms: options.paymentTerms,
      depositPercent: 0,
      depositGate: 'beforeProduction',
      sampleRequired: false,
      discount: 0,
      lines: options.lines,
    },
  });
  expect(createRes.status()).toBe(201);
  let order = (await createRes.json()) as OrderApiDto;

  // Start design -> upload proof -> share -> approve design
  let res = await request.post(`/api/orders/${order.id}/actions/start-design`, {
    headers: smHeaders,
    data: { designerId, rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as OrderApiDto;

  res = await request.post(`/api/orders/${order.id}/actions/upload-proof`, {
    headers: designerHeaders,
    data: { fileIds: [fileId], rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as OrderApiDto;

  res = await request.post(`/api/orders/${order.id}/actions/mark-proof-shared`, {
    headers: smHeaders,
    data: { channel: 'telegram', rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as OrderApiDto;

  res = await request.post(`/api/orders/${order.id}/actions/log-design-decision`, {
    headers: smHeaders,
    data: { decision: 'approved', clientContact: '0911000001', rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as OrderApiDto;

  if (order.status === 'designApproved') {
    res = await request.post(`/api/orders/${order.id}/actions/skip-sample`, {
      headers: smHeaders,
      data: { reason: 'No sample required for P10 test', rowVersion: order.rowVersion },
    });
    expect(res.status()).toBe(200);
    order = (await res.json()) as OrderApiDto;
  }

  // Add client material and mark received so materialStatus = External
  const matRes = await request.put(`/api/orders/${order.id}/materials`, {
    headers: smHeaders,
    data: {
      lines: [
        {
          orderLineId: order.lines[0].id,
          description: 'Client-supplied material',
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

  // Authorize mass production
  order = await getOrder(request, order.id, 'sm');
  res = await request.post(`/api/orders/${order.id}/actions/authorize-mass-production`, {
    headers: smHeaders,
    data: { rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as OrderApiDto;

  // Complete all mass tickets on both floors
  for (const [headers, floor] of [[printLeadHeaders, 2], [garmentLeadHeaders, 6]] as const) {
    const tRes = await request.get(`/api/tickets?floor=${floor}`, { headers });
    expect(tRes.status()).toBe(200);
    const tickets = (await tRes.json()) as TicketApiDto[];
    for (const ticket of tickets.filter((t) => t.orderId === order.id && t.type === 'mass')) {
      const completeRes = await request.post(`/api/tickets/${ticket.id}/complete`, {
        headers: smHeaders,
        data: { reason: 'Completed for P10 test', rowVersion: ticket.rowVersion },
      });
      expect(completeRes.status()).toBe(200);
    }
  }

  order = await getOrder(request, order.id, 'sm');
  expect(order.status).toBe('productionCompleted');

  const total = order.totalAmount ?? 0;
  // Create final invoice
  const invRes = await request.post(`/api/orders/${order.id}/invoices`, {
    headers: accountantHeaders,
    data: {
      type: 'final',
      amount: total,
      vatAmount: 0,
      withholdingAmount: 0,
      fiscalReceiptNo: `FS-P10-${order.orderNo}`,
    },
  });
  expect(invRes.ok()).toBe(true);

  if (options.paymentTerms === 'credit') {
    const credRes = await request.post(`/api/orders/${order.id}/credit`, {
      headers: smHeaders,
      data: {
        amount: total,
        dueDate: isoDateDaysFromNow(today, 30),
        note: 'Approved credit for P10',
      },
    });
    expect(credRes.ok()).toBe(true);
  } else {
    const payRes = await request.post(`/api/orders/${order.id}/payments`, {
      headers: accountantHeaders,
      data: {
        amount: total,
        method: 'bankTransfer',
        reference: `PAY-P10-${order.orderNo}`,
        bankName: 'CBE',
      },
    });
    expect(payRes.ok()).toBe(true);
  }

  order = await getOrder(request, order.id, 'sm');
  expect(order.status).toBe('readyForDelivery');
  return order;
}

test.describe('P10 Delivery and Closure', () => {
  test.beforeEach(async ({ request }) => {
    await resetDb(request);
  });

  test('E2E-10-01 manager delivers full quantity and order closes @P10', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-ready-for-delivery')) as unknown as SeedReadyForDeliveryResult;

    await loginAs(page, 'fm');
    await page.goto(`/orders/${seeded.orderId}`);
    await expect(page.getByTestId('order-status-badge')).toContainText(/Ready for delivery/i);
    await expect(page.getByTestId('delivery-progress')).toBeVisible();

    await page.getByTestId('action-record-delivery').click();
    await expect(page.getByTestId('delivery-qty-1')).toHaveValue('1000');
    await page.getByTestId('delivery-receiver').fill('Ato Kebede');
    await page.getByTestId('delivery-phone').fill('0911223344');
    await page.getByTestId('delivery-confirm').click();

    await expect(page.getByTestId('order-status-badge')).toContainText(/Delivered and closed/i);
    await expect(page.getByTestId('order-readonly-banner')).toBeVisible();
    await expect(page.getByTestId('action-record-delivery')).toHaveCount(0);
    await expect(page.getByTestId('action-close-order')).toHaveCount(0);
    await expect(page.getByTestId('delivery-progress')).toContainText('1000 / 1000');
    await expectNoHorizontalScroll(page);
  });

  test('E2E-10-02 partial deliveries close on the last one @P10', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-ready-for-delivery')) as unknown as SeedReadyForDeliveryResult;

    await loginAs(page, 'fm');
    await page.goto(`/orders/${seeded.orderId}`);

    // First delivery: 600 of 1000
    await page.getByTestId('action-record-delivery').click();
    await page.getByTestId('delivery-qty-1').fill('600');
    await page.getByTestId('delivery-receiver').fill('Ato Kebede');
    await page.getByTestId('delivery-phone').fill('0911223344');
    await page.getByTestId('delivery-confirm').click();

    await expect(page.getByTestId('order-status-badge')).toContainText(/Ready for delivery/i);
    await expect(page.getByTestId('delivery-progress')).toContainText('600 / 1000');

    // Second delivery: remaining 400
    await page.getByTestId('action-record-delivery').click();
    await expect(page.getByTestId('delivery-qty-1')).toHaveValue('400');
    await page.getByTestId('delivery-receiver').fill('W/ro Selam');
    await page.getByTestId('delivery-phone').fill('0911556677');
    await page.getByTestId('delivery-confirm').click();

    await expect(page.getByTestId('order-status-badge')).toContainText(/Delivered and closed/i);
    await expect(page.getByTestId('delivery-progress')).toContainText('1000 / 1000');
    await expect(page.getByTestId('order-readonly-banner')).toBeVisible();
    await expectNoHorizontalScroll(page);
  });

  test('E2E-10-03 missing receiver blocks delivery @P10', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-ready-for-delivery')) as unknown as SeedReadyForDeliveryResult;

    await loginAs(page, 'fm');
    await page.goto(`/orders/${seeded.orderId}`);
    await page.getByTestId('action-record-delivery').click();
    await page.getByTestId('delivery-phone').fill('0911223344');
    await page.getByTestId('delivery-confirm').click();

    const receiverItem = page.locator('.ant-form-item').filter({ has: page.getByTestId('delivery-receiver') });
    await expect(receiverItem.locator('.ant-form-item-explain-error')).toBeVisible();
    await expect(page.getByTestId('order-status-badge')).toContainText(/Ready for delivery/i);
    await expectNoHorizontalScroll(page);
  });

  test('E2E-10-04 second manager closes early with reason @P10', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-ready-for-delivery')) as unknown as SeedReadyForDeliveryResult;
    const order = await getOrder(request, seeded.orderId, 'sm');
    const fmHeaders = await apiAs(request, 'fm');

    const delRes = await request.post(`/api/orders/${seeded.orderId}/actions/record-delivery`, {
      headers: fmHeaders,
      data: {
        lines: [{ orderLineId: order.lines[0].id, quantity: 600 }],
        receiverName: 'Ato Kebede',
        receiverPhone: '0911223344',
        rowVersion: order.rowVersion,
      },
    });
    expect(delRes.status()).toBe(200);

    await loginAs(page, 'sm');
    await page.goto(`/orders/${seeded.orderId}`);
    await expect(page.getByTestId('delivery-progress')).toContainText('600 / 1000');

    await page.getByTestId('action-close-order').click();
    await page.getByTestId('reason-input').fill('Client accepted 600');
    await page.getByTestId('reason-confirm').click();

    await expect(page.getByTestId('order-status-badge')).toContainText(/Delivered and closed/i);
    await expect(page.getByTestId('order-readonly-banner')).toBeVisible();
    await expectNoHorizontalScroll(page);
  });

  test('E2E-10-05 closed order rejects edits but accepts credit payment @P10 @api', async ({ request }) => {
    const clientSeed = (await seed(request, 'client-basic')) as { clientId: string };
    const order = await advanceOrderToReadyForDelivery(request, {
      clientId: clientSeed.clientId,
      title: 'Closed Credit Order (P10)',
      paymentTerms: 'credit',
      lines: [
        { kind: 'print', description: 'Brochures', quantity: 100, unit: 'pcs', unitPrice: 200 },
      ],
    });

    const fmHeaders = await apiAs(request, 'fm');
    const accHeaders = await apiAs(request, 'accountant');

    // Deliver full quantity -> DeliveredAndClosed
    const delRes = await request.post(`/api/orders/${order.id}/actions/record-delivery`, {
      headers: fmHeaders,
      data: {
        lines: [{ orderLineId: order.lines[0].id, quantity: 100 }],
        receiverName: 'Ato Dawit',
        receiverPhone: '0911887766',
        rowVersion: order.rowVersion,
      },
    });
    expect(delRes.status()).toBe(200);
    const closed = (await delRes.json()) as OrderApiDto;
    expect(closed.status).toBe('deliveredAndClosed');

    // PATCH order -> 409 ORDER_LOCKED
    const today = await getServerToday(request);
    const patchRes = await request.patch(`/api/orders/${order.id}`, {
      headers: fmHeaders,
      data: {
        clientId: clientSeed.clientId,
        title: 'Should Fail Edit',
        specifications: { description: 'Edited' },
        deadline: isoDateDaysFromNow(today, 10),
        priority: 'normal',
        paymentTerms: 'credit',
        depositPercent: 0,
        depositGate: 'beforeProduction',
        sampleRequired: false,
        discount: 0,
        lines: [
          { kind: 'print', description: 'Brochures', quantity: 100, unit: 'pcs', unitPrice: 200 },
        ],
        rowVersion: closed.rowVersion,
      },
    });
    await expectProblem(patchRes, 409, 'ORDER_LOCKED');

    // Accountant records payment against open credit balance -> allowed!
    const billingBefore = await getBilling(request, order.id, 'accountant');
    expect(billingBefore.balance).toBe(20000);

    const payRes = await request.post(`/api/orders/${order.id}/payments`, {
      headers: accHeaders,
      data: {
        amount: 5000,
        method: 'cash',
        reference: 'CRD-PAY-001',
      },
    });
    expect(payRes.ok()).toBe(true);

    const billingAfter = await getBilling(request, order.id, 'accountant');
    expect(billingAfter.balance).toBe(15000);
    expect(billingAfter.paid).toBe(5000);
  });

  test('E2E-10-06 AT-13 cancel releases reservations @P10', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-sample-approved-ready')) as unknown as SeedSampleApprovedReadyResult;

    const before = await getStockBalance(request, seeded.itemCode, 'STORE_2F');
    expect(before.reserved).toBe(1000);
    expect(before.available).toBe(200);

    await loginAs(page, 'sm');
    await page.goto(`/orders/${seeded.orderId}`);
    await page.getByTestId('action-cancel').click();
    await page.getByTestId('reason-input').fill('AT-13 client cancelled');
    await page.getByTestId('reason-confirm').click();

    await expect(page.getByTestId('order-status-badge')).toContainText(/Cancelled/i);
    await expect(page.getByTestId('order-readonly-banner')).toBeVisible();

    const after = await getStockBalance(request, seeded.itemCode, 'STORE_2F');
    expect(after.available).toBe(1200);
    expect(after.reserved).toBe(0);
    await expectNoHorizontalScroll(page);
  });

  test('E2E-10-07 cancel during production closes floor ticket @P10 @floor', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-sample-approved-ready')) as unknown as SeedSampleApprovedReadyResult;
    const smHeaders = await apiAs(request, 'sm');
    const orderBefore = await getOrder(request, seeded.orderId, 'sm');

    // Authorize mass production -> issues 1000 sheets and opens mass ticket on Floor 2
    const authRes = await request.post(`/api/orders/${seeded.orderId}/actions/authorize-mass-production`, {
      headers: smHeaders,
      data: { rowVersion: orderBefore.rowVersion },
    });
    expect(authRes.status()).toBe(200);

    const stockBeforeCancel = await getStockBalance(request, seeded.itemCode, 'STORE_2F');

    await loginAs(page, 'sm');
    await page.goto(`/orders/${seeded.orderId}`);
    await page.getByTestId('action-cancel').click();
    await page.getByTestId('reason-input').fill('Cancelled during production');
    await page.getByTestId('reason-confirm').click();

    await expect(page.getByTestId('order-status-badge')).toContainText(/Cancelled/i);
    await expect(page.getByTestId('order-readonly-banner')).toBeVisible();

    // Issued stock unchanged
    const stockAfterCancel = await getStockBalance(request, seeded.itemCode, 'STORE_2F');
    expect(stockAfterCancel.onHand).toBe(stockBeforeCancel.onHand);
    expect(stockAfterCancel.reserved).toBe(stockBeforeCancel.reserved);

    // Print lead /floor no longer lists the ticket as active
    await logout(page);
    await loginAs(page, 'printlead');
    await page.goto('/floor');
    await expect(page.getByTestId('floor-queue')).toBeVisible();
    await expect(page.getByTestId('ticket-card').filter({ hasText: seeded.orderNo })).toHaveCount(0);
    await expectNoHorizontalScroll(page);
  });

  test('E2E-10-08 delivery dialog with photo on phone @P10', async ({ page, request }, testInfo) => {
    const seeded = (await seed(request, 'order-ready-for-delivery')) as unknown as SeedReadyForDeliveryResult;

    await loginAs(page, 'fm');
    await page.goto(`/orders/${seeded.orderId}`);
    await page.getByTestId('action-record-delivery').click();

    const isMobileViewport = testInfo.project.name === 'mobile' || testInfo.project.name === 'small';
    if (isMobileViewport) {
      await expect(page.locator('.ant-drawer:visible')).toBeVisible();
    }

    const photoInput = page.getByTestId('delivery-photo');
    await expect(photoInput).toBeAttached();
    const captureAttr = await photoInput.getAttribute('capture');
    expect(captureAttr).toBeTruthy();

    await photoInput.setInputFiles({
      name: 'signed-delivery-note.png',
      mimeType: 'image/png',
      buffer: TINY_PNG,
    });
    await expect(page.getByText('signed-delivery-note.png')).toBeVisible();

    await page.getByTestId('delivery-receiver').fill('Ato Tekle');
    await page.getByTestId('delivery-phone').fill('0911998877');
    await page.getByTestId('delivery-confirm').click();

    await expect(page.getByTestId('order-status-badge')).toContainText(/Delivered and closed/i);
    await expect(page.getByTestId('delivery-progress')).toContainText('Ato Tekle');
    await expectNoHorizontalScroll(page);
  });

  test('E2E-10-09 full order lifecycle printing @P10', async ({ page, request }) => {
    test.setTimeout(120_000);
    const today = await getServerToday(request);
    const deadline = isoDateDaysFromNow(today, 10);

    // 1. First Manager creates client via UI
    await loginAs(page, 'fm');
    await openNav(page);
    await page.getByTestId('nav-item-clients').click();
    await expect(page).toHaveURL(/\/clients$/);
    await page.getByTestId('clients-create').click();
    await page.getByTestId('clients-form-name').fill('Lifecycle Print Client');
    await selectRoleOption(page, 'clients-form-type', 'Company');
    await page.getByTestId('clients-form-phone').fill('0911334455');
    await page.getByTestId('clients-form-save').click();
    await expect(page).toHaveURL(/\/clients\/[0-9a-f-]+$/);

    // 2. First Manager creates printing order via UI
    await openNav(page);
    await page.getByTestId('nav-item-orders').click();
    await expect(page).toHaveURL(/\/orders$/);
    await page.getByTestId('orders-create').click();
    await expect(page).toHaveURL(/\/orders\/create$/);

    await selectRoleOption(page, 'order-form-client', 'Lifecycle Print Client');
    await page.getByTestId('order-form-title').fill('Lifecycle Flyers');
    await page.getByTestId('order-form-deadline').fill(deadline);
    await selectRoleOption(page, 'order-form-payment-terms', 'On delivery');
    await selectRoleOption(page, 'order-line-kind', 'Print');
    await page.getByTestId('order-line-description').nth(0).fill('A4 glossy flyer');
    await page.getByTestId('order-line-quantity').nth(0).fill('100');
    await page.getByTestId('order-line-unit').nth(0).fill('sheet');
    await page.getByTestId('order-line-unit-price').nth(0).fill('50');
    await page.getByTestId('order-save').click();

    await expect(page).toHaveURL(/\/orders\/[0-9a-f-]+$/);
    const orderUrl = page.url();
    await expect(page.locator('h1')).toContainText(/TZ-\d{4}-\d{5}/);
    const orderNoMatch = (await page.locator('h1').textContent())?.match(/TZ-\d{4}-\d{5}/);
    expect(orderNoMatch).toBeTruthy();
    const orderNo = orderNoMatch![0];

    // 3. Second Manager starts design and assigns designer1
    await logout(page);
    await loginAs(page, 'sm');
    await page.goto(orderUrl);
    await page.getByTestId('action-start-design').click();
    await selectDropdownOption(page, page.getByTestId('start-design-designer'), /designer1/i);
    await page.getByTestId('start-design-confirm').click();
    await expect(page.getByTestId('order-status-badge')).toContainText(/Design in progress/i);

    // 4. Designer uploads proof
    await logout(page);
    await loginAs(page, 'designer1');
    await page.goto(orderUrl);
    await page.getByTestId('action-upload-proof').click();
    await page.getByTestId('proof-upload').setInputFiles({
      name: 'lifecycle-proof.png',
      mimeType: 'image/png',
      buffer: TINY_PNG,
    });
    await expect(page.getByTestId('proof-upload-list')).toContainText('lifecycle-proof.png');
    await page.getByTestId('upload-proof-confirm').click();
    await expect(page.getByTestId('order-status-badge')).toContainText(/Proof uploaded/i);

    // 5. First Manager shares proof and logs Gate 1 approval
    await logout(page);
    await loginAs(page, 'fm');
    await page.goto(orderUrl);
    await page.getByTestId('action-mark-proof-shared').click();
    await selectDropdownOption(page, page.getByTestId('share-channel'), /Telegram/i);
    await page.getByTestId('share-proof-confirm').click();
    await expect(page.getByTestId('order-status-badge')).toContainText(/Awaiting design approval/i);

    await page.getByTestId('action-log-design-decision').click();
    await selectDropdownOption(page, page.getByTestId('decision-select'), /Approved/i);
    await page.getByTestId('decision-contact').fill('Ato Lifecycle');
    await page.getByTestId('decision-confirm').click();
    await expect(page.getByTestId('order-status-badge')).toContainText(/Sample in production/i);

    // 6. Print lead produces sample on /floor
    await logout(page);
    await loginAs(page, 'printlead');
    await page.goto('/floor');
    await expect(page.getByTestId('floor-queue')).toBeVisible();
    const sampleCard = page.getByTestId('ticket-card').filter({ hasText: orderNo }).first();
    await expect(sampleCard).toBeVisible();
    await sampleCard.getByTestId('sample-photo-input').setInputFiles({
      name: 'lifecycle-sample.png',
      mimeType: 'image/png',
      buffer: TINY_PNG,
    });
    await expect(sampleCard.getByTestId('sample-photos').locator('img')).toHaveCount(1);
    await sampleCard.getByTestId('ticket-mark-ready').click();
    await expect(sampleCard).toContainText(/Ready/i);

    // 7. Second Manager presents sample and logs Gate 2 approval
    await logout(page);
    await loginAs(page, 'sm');
    await page.goto(orderUrl);
    await page.getByTestId('action-mark-sample-presented').click();
    await expect(page.getByTestId('order-status-badge')).toContainText(/Awaiting sample approval/i);

    await page.getByTestId('action-log-sample-decision').click();
    await selectDropdownOption(page, page.getByTestId('decision-select'), /Approved/i);
    await page.getByTestId('decision-confirm').click();
    await expect(page.getByTestId('order-status-badge')).toContainText(/Sample approved/i);

    // 8. Second Manager adds client material & receives it so gate = External
    await page.getByTestId('tab-materials').click();
    await expect(page.getByTestId('material-status')).toBeVisible();
    await page.getByTestId('material-add').click();
    const matLine = page.getByTestId('material-line').first();
    await selectDropdownOption(page, matLine.locator('.ant-select').first(), /Client/i);
    await matLine.locator('input[type="text"], input:not([readonly]):not([role="combobox"]):not([inputmode="decimal"])').first().fill('Client paper');
    await matLine.locator('input[inputmode="decimal"]').fill('10');
    await matLine.locator('input[type="text"], input:not([readonly]):not([role="combobox"]):not([inputmode="decimal"])').last().fill('pack');
    await page.getByTestId('material-save').click();
    await expect(page.getByTestId('material-status')).toContainText(/Awaiting client material/i);

    await page.getByTestId('client-receipt').first().click();
    await page.getByTestId('client-receipt-qty').fill('10');
    await page.getByTestId('client-receipt-submit').click();
    await expect(page.getByTestId('material-status')).toContainText(/External/i);

    // 9. Second Manager authorizes mass production
    await page.goto(orderUrl);
    await page.getByTestId('action-authorize-mass-production').click();
    await expect(page.getByTestId('authorize-preview')).toBeVisible();
    await expect(page.getByTestId('authorize-confirm')).toBeEnabled();
    await page.getByTestId('authorize-confirm').click();
    await expect(page.getByTestId('order-status-badge')).toContainText(/Mass production active/i);

    // 10. Print lead logs mass output and completes ticket on /floor
    await logout(page);
    await loginAs(page, 'printlead');
    await page.goto('/floor');
    const massCard = page.getByTestId('ticket-card').filter({ hasText: orderNo }).filter({ hasText: /Mass/i }).first();
    await expect(massCard).toBeVisible();
    await massCard.getByTestId('output-good').fill('100');
    await massCard.getByTestId('output-submit').click();
    await expect(massCard.getByTestId('ticket-progress')).toContainText('100 / 100');
    await massCard.getByTestId('ticket-complete').click();
    const completeModal = page.locator('.ant-modal');
    await expect(completeModal).toBeVisible();
    await completeModal.getByRole('button', { name: /Confirm completion/i }).click();
    await expect(completeModal).toBeHidden();

    // 11. Accountant creates final invoice and records full payment
    await logout(page);
    await loginAs(page, 'accountant');
    await page.goto(orderUrl);
    await expect(page.getByTestId('order-status-badge')).toContainText(/Production completed/i);
    await page.getByTestId('tab-billing').click();
    await expect(page.getByTestId('order-balance')).toBeVisible();

    await page.getByTestId('invoice-create').click();
    const invoiceSheet = page.locator('.ant-modal-content:visible, .ant-drawer-content:visible').last();
    await expect(invoiceSheet).toBeVisible();
    await selectDropdownOption(page, invoiceSheet.locator('.ant-select').first(), /Final/i);
    await invoiceSheet.locator('input:not([role="combobox"])').nth(3).fill('FS-LIFE-001');
    await invoiceSheet.getByRole('button', { name: /create invoice|ደረሰኝ ፍጠር/i }).click();
    await expect(invoiceSheet).toBeHidden();

    await page.getByTestId('payment-create').click();
    await selectDropdownOption(page, page.getByTestId('payment-method'), /Cash/i);
    await page.getByTestId('payment-amount').fill('5000');
    await page.getByTestId('payment-reference').fill('PAY-LIFE-001');
    const paySheet = page.locator('.ant-modal-content:visible, .ant-drawer-content:visible').last();
    await paySheet.getByRole('button', { name: /record payment|ክፍያ መዝግብ/i }).click();
    await expect(page.getByTestId('order-balance')).toContainText('0.00');

    // 12. First Manager records full delivery and closes the order
    await logout(page);
    await loginAs(page, 'fm');
    await page.goto(orderUrl);
    await expect(page.getByTestId('order-status-badge')).toContainText(/Ready for delivery/i);
    await page.getByTestId('action-record-delivery').click();
    await page.getByTestId('delivery-receiver').fill('Ato Lifecycle');
    await page.getByTestId('delivery-phone').fill('0911334455');
    await page.getByTestId('delivery-confirm').click();

    await expect(page.getByTestId('order-status-badge')).toContainText(/Delivered and closed/i);
    await expect(page.getByTestId('order-readonly-banner')).toBeVisible();
    await expectNoHorizontalScroll(page);
  });

  test('E2E-10-10 mixed order delivers line by line @P10', async ({ page, request }) => {
    const clientSeed = (await seed(request, 'client-basic')) as { clientId: string };
    const order = await advanceOrderToReadyForDelivery(request, {
      clientId: clientSeed.clientId,
      title: 'Mixed Delivery Order (P10)',
      paymentTerms: 'onDelivery',
      lines: [
        { kind: 'print', description: 'Banner', quantity: 2, unit: 'pcs', unitPrice: 850 },
        {
          kind: 'garment',
          description: 'T-shirt',
          quantity: 100,
          unit: 'pcs',
          unitPrice: 250,
          sizeBreakdown: { S: 40, M: 60 },
        },
      ],
    });

    await loginAs(page, 'fm');
    await page.goto(`/orders/${order.id}`);
    await expect(page.getByTestId('order-status-badge')).toContainText(/Ready for delivery/i);

    // Deliver Banner 2 only, set T-shirt to 0
    await page.getByTestId('action-record-delivery').click();
    await expect(page.getByTestId('delivery-qty-1')).toHaveValue('2');
    await expect(page.getByTestId('delivery-qty-2')).toHaveValue('100');
    await page.getByTestId('delivery-qty-2').fill('0');
    await page.getByTestId('delivery-receiver').fill('Ato Kebede');
    await page.getByTestId('delivery-phone').fill('0911223344');
    await page.getByTestId('delivery-confirm').click();

    await expect(page.getByTestId('order-status-badge')).toContainText(/Ready for delivery/i);
    const progress = page.getByTestId('delivery-progress');
    await expect(progress).toContainText('2 / 2');
    await expect(progress).toContainText('0 / 100');

    // Deliver T-shirt 100 -> Delivered and closed
    await page.getByTestId('action-record-delivery').click();
    await expect(page.getByTestId('delivery-qty-2')).toHaveValue('100');
    await page.getByTestId('delivery-receiver').fill('W/ro Tigist');
    await page.getByTestId('delivery-phone').fill('0911667788');
    await page.getByTestId('delivery-confirm').click();

    await expect(page.getByTestId('order-status-badge')).toContainText(/Delivered and closed/i);
    await expect(progress).toContainText('2 / 2');
    await expect(progress).toContainText('100 / 100');
    await expect(page.getByTestId('order-readonly-banner')).toBeVisible();
    await expectNoHorizontalScroll(page);
  });
});
