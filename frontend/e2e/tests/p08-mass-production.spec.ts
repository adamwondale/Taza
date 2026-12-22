import { expect, test } from '@playwright/test';
import type { APIRequestContext, Page } from '@playwright/test';
import { apiAs, loginAs, logout } from '../support/auth';
import { expectNoHorizontalScroll, resetDb, seed } from '../support/helpers';

const TINY_PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
  'base64',
);

const MONEY_TEXT_REGEX = /\bETB\b|\bBirr\b|\bBr\.?\b|\bብር\b/i;

interface SeedReadyOrderResult {
  clientId: string;
  orderId: string;
  orderNo: string;
  itemId: string;
  itemCode: string;
}

interface SeedMixedOrderResult {
  clientId: string;
  orderId: string;
  orderNo: string;
}

interface TicketApiDto {
  id: string;
  orderId: string;
  orderLineId: string;
  type: 'sample' | 'mass';
  floor: number;
  targetQty: number;
  status: string;
  goodQty: number;
  wasteQty: number;
  rowVersion: number;
  materials: Array<{
    id: string;
    description: string;
    source: string;
    stage: string;
  }>;
  sizeProgress?: Array<{
    size: string;
    targetQty: number;
    goodQty: number;
    wasteQty: number;
    isComplete: boolean;
  }>;
}

async function getOrder(request: APIRequestContext, role: 'sm' | 'fm' | 'accountant', orderId: string) {
  const headers = await apiAs(request, role);
  const res = await request.get(`/api/orders/${orderId}`, { headers });
  expect(res.status()).toBe(200);
  return (await res.json()) as {
    id: string;
    orderNo: string;
    status: string;
    materialStatus: string;
    rowVersion: number;
    lines: Array<{ id: string; kind: string; description: string; quantity: number }>;
  };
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
  }>;
  const match = rows.find((r) => r.itemCode === itemCode && r.locationCode === locationCode);
  expect(match).toBeDefined();
  return match!;
}

async function getOrderTickets(request: APIRequestContext, role: 'sm' | 'printlead' | 'garmentlead', orderId: string) {
  const headers = await apiAs(request, role);
  const res = await request.get('/api/tickets', { headers });
  expect(res.status()).toBe(200);
  const tickets = (await res.json()) as TicketApiDto[];
  return tickets.filter((t) => t.orderId === orderId && t.type === 'mass');
}

async function uploadTestProofFile(request: APIRequestContext): Promise<string> {
  const headers = await apiAs(request, 'designer1');
  const res = await request.post('/api/files', {
    headers,
    multipart: {
      file: {
        name: 'proof-p08.png',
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

async function createSampleApprovedOrder(
  request: APIRequestContext,
  options: {
    clientId: string;
    title: string;
    line:
      | { kind: 'print'; description: string; quantity: number; unit: string; unitPrice: number }
      | {
          kind: 'garment';
          description: string;
          quantity: number;
          unit: string;
          unitPrice: number;
          sizeBreakdown: Record<string, number>;
        };
  },
): Promise<{ id: string; rowVersion: number; lineId: string }> {
  const fmHeaders = await apiAs(request, 'fm');
  const smHeaders = await apiAs(request, 'sm');
  const designerHeaders = await apiAs(request, 'designer1');
  const deadline = new Date(Date.now() + 7 * 86_400_000).toISOString().slice(0, 10);

  const createRes = await request.post('/api/orders', {
    headers: fmHeaders,
    data: {
      clientId: options.clientId,
      title: options.title,
      specifications: { description: `${options.title} specs` },
      deadline,
      priority: 'normal',
      sampleRequired: false,
      paymentTerms: 'onDelivery',
      depositPercent: 0,
      depositGate: 'beforeProduction',
      discount: 0,
      lines: [options.line],
    },
  });
  expect(createRes.status()).toBe(201);
  let order = (await createRes.json()) as {
    id: string;
    rowVersion: number;
    lines: Array<{ id: string }>;
  };
  const lineId = order.lines[0].id;

  const designerId = await getDesignerUserId(request);
  let res = await request.post(`/api/orders/${order.id}/actions/start-design`, {
    headers: smHeaders,
    data: { designerId, rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as typeof order;

  const fileId = await uploadTestProofFile(request);
  res = await request.post(`/api/orders/${order.id}/actions/upload-proof`, {
    headers: designerHeaders,
    data: { fileIds: [fileId], rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as typeof order;

  res = await request.post(`/api/orders/${order.id}/actions/mark-proof-shared`, {
    headers: fmHeaders,
    data: { channel: 'telegram', rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as typeof order;

  res = await request.post(`/api/orders/${order.id}/actions/log-design-decision`, {
    headers: fmHeaders,
    data: { decision: 'approved', clientContact: 'Client Phone', rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as typeof order;

  res = await request.post(`/api/orders/${order.id}/actions/skip-sample`, {
    headers: smHeaders,
    data: { reason: 'Client waived sample for P08 test', rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
  order = (await res.json()) as typeof order;

  return { id: order.id, rowVersion: order.rowVersion, lineId };
}

async function authorizeReadyOrderViaApi(request: APIRequestContext, orderId: string) {
  const smHeaders = await apiAs(request, 'sm');
  const order = await getOrder(request, 'sm', orderId);
  const res = await request.post(`/api/orders/${orderId}/actions/authorize-mass-production`, {
    headers: smHeaders,
    data: { rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
}

async function assignTicketViaApi(
  request: APIRequestContext,
  lead: 'printlead' | 'garmentlead',
  operatorUsername: 'printop' | 'garmentop',
  ticketId: string,
  rowVersion: number,
) {
  const leadHeaders = await apiAs(request, lead);
  const opsRes = await request.get('/api/tickets/operators', { headers: leadHeaders });
  expect(opsRes.status()).toBe(200);
  const ops = (await opsRes.json()) as Array<{ id: string; name: string }>;
  const targetOp = ops.find((o) => o.name.toLowerCase().includes(operatorUsername === 'printop' ? 'print' : 'garment')) ?? ops[0];
  expect(targetOp).toBeDefined();

  const assignRes = await request.post(`/api/tickets/${ticketId}/assign`, {
    headers: leadHeaders,
    data: { userIds: [targetOp.id], rowVersion },
  });
  expect(assignRes.status()).toBe(200);
}

async function openReadyOrderCard(page: Page, orderNo: string) {
  await page.goto('/floor');
  await expect(page.getByTestId('floor-queue')).toBeVisible();
  const card = page.getByTestId('ticket-card').filter({ hasText: orderNo }).first();
  await expect(card).toBeVisible();
  return card;
}

test.describe('P08 Mass Production', () => {
  test.beforeEach(async ({ request }) => {
    await resetDb(request);
  });

  test('E2E-08-01 AT-06 authorization deducts reserved stock @P08', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-sample-approved-ready')) as unknown as SeedReadyOrderResult;

    await loginAs(page, 'sm');
    await page.goto('/dashboard');
    const readyWidget = page.getByTestId('ready-to-authorize');
    await expect(readyWidget).toBeVisible();
    await expect(readyWidget).toContainText(seeded.orderNo);

    await page.goto(`/orders/${seeded.orderId}`);
    await page.getByTestId('action-authorize-mass-production').click();

    const preview = page.getByTestId('authorize-preview');
    await expect(preview).toBeVisible();
    await expect(preview).toContainText('PAPER-A4-80 −1000');
    await page.getByTestId('authorize-confirm').click();

    await expect(page.getByTestId('order-status-badge')).toContainText(/Mass production active/i);

    const balance = await getStockBalance(request, 'PAPER-A4-80', 'STORE_2F');
    expect(balance.onHand).toBe(200);
    expect(balance.reserved).toBe(0);

    const smHeaders = await apiAs(request, 'sm');
    const movRes = await request.get('/api/stock/movements?itemCode=PAPER-A4-80', { headers: smHeaders });
    expect(movRes.status()).toBe(200);
    const movBody = (await movRes.json()) as {
      items?: Array<{ type: string; quantity: number; reference: string | null }>;
    };
    const movements = Array.isArray(movBody) ? movBody : (movBody.items ?? []);
    const issueMov = movements.find((m) => m.type.toLowerCase() === 'issue' && m.quantity === -1000);
    expect(issueMov).toBeDefined();
    expect(issueMov!.reference ?? '').toContain(seeded.orderNo);
  });

  test('E2E-08-02 shortage blocks authorization with message @P08', async ({ page, request }) => {
    const items = (await seed(request, 'items-basic')) as { paperId: string };
    const client = (await seed(request, 'client-basic')) as { clientId: string };
    const order = await createSampleApprovedOrder(request, {
      clientId: client.clientId,
      title: 'Shortage Print Order',
      line: { kind: 'print', description: 'Flyers', quantity: 500, unit: 'pcs', unitPrice: 10 },
    });

    const smHeaders = await apiAs(request, 'sm');
    const matRes = await request.put(`/api/orders/${order.id}/materials`, {
      headers: smHeaders,
      data: {
        lines: [
          {
            orderLineId: order.lineId,
            itemId: items.paperId,
            description: 'A4 Paper',
            quantity: 500,
            unit: 'sheet',
            source: 'Taza',
            stage: 'Production',
          },
        ],
      },
    });
    expect(matRes.status()).toBe(200);

    await loginAs(page, 'sm');
    await page.goto(`/orders/${order.id}`);

    const btn = page.getByTestId('action-authorize-mass-production');
    await expect(btn).toBeDisabled();
    await expect(page.getByTestId('action-blocked-reason')).toContainText(/Materials must be ready/i);

    const freshOrder = await getOrder(request, 'sm', order.id);
    const apiRes = await request.post(`/api/orders/${order.id}/actions/authorize-mass-production`, {
      headers: smHeaders,
      data: { rowVersion: freshOrder.rowVersion },
    });
    expect(apiRes.status()).toBe(409);
    const errBody = (await apiRes.json()) as { code?: string };
    expect(errBody.code).toBe('ORDER_MATERIALS_NOT_READY');

    const afterOrder = await getOrder(request, 'sm', order.id);
    expect(afterOrder.status).toBe('sampleApproved');
  });

  test('E2E-08-03 AT-07 client material order leaves stock untouched @P08', async ({ page, request }) => {
    await seed(request, 'stock-paper-1200');
    const client = (await seed(request, 'client-basic')) as { clientId: string };
    const before = await getStockBalance(request, 'PAPER-A4-80', 'STORE_2F');

    const order = await createSampleApprovedOrder(request, {
      clientId: client.clientId,
      title: 'Client Material Garment',
      line: {
        kind: 'garment',
        description: 'Client Cotton Shirts',
        quantity: 50,
        unit: 'pcs',
        unitPrice: 200,
        sizeBreakdown: { M: 25, L: 25 },
      },
    });

    const smHeaders = await apiAs(request, 'sm');
    const matRes = await request.put(`/api/orders/${order.id}/materials`, {
      headers: smHeaders,
      data: {
        lines: [
          {
            orderLineId: order.lineId,
            description: 'Client-supplied cotton',
            quantity: 50,
            unit: 'm',
            source: 'Client',
            stage: 'Production',
          },
        ],
      },
    });
    expect(matRes.status()).toBe(200);
    const mats = (await matRes.json()) as { lines: Array<{ id: string }> };

    const recRes = await request.post(`/api/orders/${order.id}/materials/${mats.lines[0].id}/receipts`, {
      headers: smHeaders,
      data: { qtyReceived: 50, conditionNote: 'Good condition' },
    });
    expect(recRes.status()).toBe(200);

    await loginAs(page, 'sm');
    await page.goto(`/orders/${order.id}`);
    await page.getByTestId('action-authorize-mass-production').click();
    await expect(page.getByTestId('authorize-preview')).toBeVisible();
    await page.getByTestId('authorize-confirm').click();

    await expect(page.getByTestId('order-status-badge')).toContainText(/Mass production active/i);
    const after = await getStockBalance(request, 'PAPER-A4-80', 'STORE_2F');
    expect(after.onHand).toBe(before.onHand);
    expect(after.reserved).toBe(before.reserved);
  });

  test('E2E-08-04 AT-08 floor logs output and completes @P08 @floor', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-sample-approved-ready')) as unknown as SeedReadyOrderResult;
    await authorizeReadyOrderViaApi(request, seeded.orderId);

    const massTickets = await getOrderTickets(request, 'printlead', seeded.orderId);
    expect(massTickets).toHaveLength(1);
    await assignTicketViaApi(request, 'printlead', 'printop', massTickets[0].id, massTickets[0].rowVersion);

    await loginAs(page, 'printop');
    const opCard = await openReadyOrderCard(page, seeded.orderNo);
    await expect(opCard).not.toContainText(MONEY_TEXT_REGEX);
    await expectNoHorizontalScroll(page);

    await opCard.getByTestId('output-good').fill('600');
    await opCard.getByTestId('output-submit').click();
    await expect(opCard.getByTestId('ticket-progress')).toContainText('600 / 1000');

    await opCard.getByTestId('output-good').fill('400');
    await opCard.getByTestId('output-submit').click();
    await expect(opCard.getByTestId('ticket-progress')).toContainText('1000 / 1000');

    await logout(page);
    await loginAs(page, 'printlead');
    const leadCard = await openReadyOrderCard(page, seeded.orderNo);
    await leadCard.getByTestId('ticket-complete').click();
    const modal = page.locator('.ant-modal');
    await expect(modal).toBeVisible();
    await modal.getByRole('button', { name: /Confirm completion/i }).click();
    await expect(modal).toBeHidden();

    const completedOrder = await getOrder(request, 'sm', seeded.orderId);
    expect(completedOrder.status).toBe('productionCompleted');

    for (const role of ['sm', 'fm', 'accountant'] as const) {
      const headers = await apiAs(request, role);
      const nRes = await request.get('/api/notifications', { headers });
      expect(nRes.status()).toBe(200);
      const nBody = (await nRes.json()) as { items?: Array<{ title?: string; type?: string }> };
      const list = Array.isArray(nBody) ? nBody : (nBody.items ?? []);
      const found = list.some((n) => (n.title ?? '').toLowerCase().includes('production') || (n.type ?? '').toLowerCase().includes('production'));
      expect(found).toBe(true);
    }
  });

  test('E2E-08-05 completion below target needs supervisor override @P08 @floor', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-sample-approved-ready')) as unknown as SeedReadyOrderResult;
    await authorizeReadyOrderViaApi(request, seeded.orderId);

    const massTickets = await getOrderTickets(request, 'printlead', seeded.orderId);
    const ticketId = massTickets[0].id;
    const leadHeaders = await apiAs(request, 'printlead');
    const outRes = await request.post(`/api/tickets/${ticketId}/outputs`, {
      headers: leadHeaders,
      data: { goodQty: 980, wasteQty: 20 },
    });
    expect(outRes.status()).toBe(200);

    await loginAs(page, 'printlead');
    const leadCard = await openReadyOrderCard(page, seeded.orderNo);
    await leadCard.getByTestId('ticket-complete').click();
    const leadModal = page.locator('.ant-modal');
    await expect(leadModal).toBeVisible();
    await leadModal.getByRole('button', { name: /Confirm completion/i }).click();
    await expect(leadModal).toContainText(/target/i);
    await leadModal.getByRole('button', { name: /close/i }).first().click();

    await logout(page);
    await loginAs(page, 'sm');
    const smCard = await openReadyOrderCard(page, seeded.orderNo);
    await smCard.getByTestId('ticket-complete').click();
    const smModal = page.locator('.ant-modal');
    await expect(smModal).toBeVisible();
    await smModal.getByTestId('override-reason').fill('20 spoiled, client agreed');
    await smModal.getByRole('button', { name: /Confirm completion/i }).click();
    await expect(smModal).toBeHidden();

    const afterOrder = await getOrder(request, 'sm', seeded.orderId);
    expect(afterOrder.status).toBe('productionCompleted');
  });

  test('E2E-08-06 extra usage and returns update stock and usage report @P08', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-sample-approved-ready')) as unknown as SeedReadyOrderResult;
    await authorizeReadyOrderViaApi(request, seeded.orderId);

    const massTickets = await getOrderTickets(request, 'printlead', seeded.orderId);
    const ticket = massTickets[0];
    const leadHeaders = await apiAs(request, 'printlead');
    const outRes = await request.post(`/api/tickets/${ticket.id}/outputs`, {
      headers: leadHeaders,
      data: { goodQty: 1000, wasteQty: 0 },
    });
    expect(outRes.status()).toBe(200);
    const updatedTicket = (await outRes.json()) as TicketApiDto;
    const matId = updatedTicket.materials.find((m) => m.source.toLowerCase() === 'taza')!.id;

    const completeRes = await request.post(`/api/tickets/${ticket.id}/complete`, {
      headers: leadHeaders,
      data: {
        extraIssued: [{ materialRequirementId: matId, quantity: 20 }],
        returned: [{ materialRequirementId: matId, quantity: 50 }],
        rowVersion: updatedTicket.rowVersion,
      },
    });
    expect(completeRes.status()).toBe(200);

    const balance = await getStockBalance(request, 'PAPER-A4-80', 'STORE_2F');
    expect(balance.onHand).toBe(230);

    await loginAs(page, 'sm');
    await page.goto(`/orders/${seeded.orderId}`);
    await page.getByRole('tab', { name: /Materials/i }).click();
    const usagePanel = page.getByTestId('usage-panel');
    await expect(usagePanel).toBeVisible();
    await expect(usagePanel).toContainText('1000');
    await expect(usagePanel).toContainText('1020');
    await expect(usagePanel).toContainText('50');
    await expect(usagePanel).toContainText('970');
  });

  test('E2E-08-07 garment output tracked per size @P08 @floor', async ({ page, request }) => {
    const client = (await seed(request, 'client-basic')) as { clientId: string };
    const order = await createSampleApprovedOrder(request, {
      clientId: client.clientId,
      title: 'Garment Per Size Order',
      line: {
        kind: 'garment',
        description: 'Polo Shirts',
        quantity: 100,
        unit: 'pcs',
        unitPrice: 250,
        sizeBreakdown: { S: 40, M: 60 },
      },
    });

    const smHeaders = await apiAs(request, 'sm');
    const matRes = await request.put(`/api/orders/${order.id}/materials`, {
      headers: smHeaders,
      data: {
        lines: [
          {
            orderLineId: order.lineId,
            description: 'Client polo fabric',
            quantity: 100,
            unit: 'm',
            source: 'Client',
            stage: 'Production',
          },
        ],
      },
    });
    expect(matRes.status()).toBe(200);
    const mats = (await matRes.json()) as { lines: Array<{ id: string }> };
    await request.post(`/api/orders/${order.id}/materials/${mats.lines[0].id}/receipts`, {
      headers: smHeaders,
      data: { qtyReceived: 100 },
    });

    await authorizeReadyOrderViaApi(request, order.id);
    const massTickets = await getOrderTickets(request, 'garmentlead', order.id);
    expect(massTickets).toHaveLength(1);
    await assignTicketViaApi(request, 'garmentlead', 'garmentop', massTickets[0].id, massTickets[0].rowVersion);

    await loginAs(page, 'garmentop');
    const detail = await getOrder(request, 'sm', order.id);
    const card = await openReadyOrderCard(page, detail.orderNo);
    await expect(card.getByTestId('output-size-S')).toBeVisible();
    await expect(card.getByTestId('output-size-M')).toBeVisible();

    await card.getByTestId('output-size-S').fill('40');
    await card.getByTestId('output-size-M').fill('60');
    await card.getByTestId('output-submit').click();

    await expect(card.getByTestId('ticket-progress')).toContainText('100 / 100');
    await expect(card.getByTestId('ticket-progress')).toContainText('S: 40/40');
    await expect(card.getByTestId('ticket-progress')).toContainText('M: 60/60');
    await expectNoHorizontalScroll(page);
  });

  test('E2E-08-08 first manager cannot authorize @P08 @api', async ({ request }) => {
    const seeded = (await seed(request, 'order-sample-approved-ready')) as unknown as SeedReadyOrderResult;
    const fmHeaders = await apiAs(request, 'fm');
    const order = await getOrder(request, 'fm', seeded.orderId);

    const res = await request.post(`/api/orders/${seeded.orderId}/actions/authorize-mass-production`, {
      headers: fmHeaders,
      data: { rowVersion: order.rowVersion },
    });
    expect(res.status()).toBe(403);
  });

  test('E2E-08-09 output entry usable on small phones @P08 @floor', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-sample-approved-ready')) as unknown as SeedReadyOrderResult;
    await authorizeReadyOrderViaApi(request, seeded.orderId);
    const massTickets = await getOrderTickets(request, 'printlead', seeded.orderId);
    await assignTicketViaApi(request, 'printlead', 'printop', massTickets[0].id, massTickets[0].rowVersion);

    await loginAs(page, 'printop');
    const card = await openReadyOrderCard(page, seeded.orderNo);

    const goodInput = card.getByTestId('output-good');
    const wasteInput = card.getByTestId('output-waste');
    const submitBtn = card.getByTestId('output-submit');

    await expect(goodInput).toHaveAttribute('inputmode', 'numeric');
    await expect(wasteInput).toHaveAttribute('inputmode', 'numeric');
    const box = await submitBtn.boundingBox();
    expect(box).not.toBeNull();
    expect(box!.height).toBeGreaterThanOrEqual(44);
    await expect(card).not.toContainText(MONEY_TEXT_REGEX);
    await expectNoHorizontalScroll(page);
  });

  test('E2E-08-10 mixed order completes only when both floors finish @P08 @floor', async ({ page, request }) => {
    const seeded = (await seed(request, 'order-sample-approved-mixed')) as unknown as SeedMixedOrderResult;
    await authorizeReadyOrderViaApi(request, seeded.orderId);

    const printTickets = await getOrderTickets(request, 'printlead', seeded.orderId);
    const garmentTickets = await getOrderTickets(request, 'garmentlead', seeded.orderId);
    expect(printTickets.some((t) => t.floor === 2)).toBe(true);
    expect(garmentTickets.some((t) => t.floor === 6)).toBe(true);

    const printTicket = printTickets.find((t) => t.floor === 2)!;
    const garmentTicket = garmentTickets.find((t) => t.floor === 6)!;

    const printLeadHeaders = await apiAs(request, 'printlead');
    await request.post(`/api/tickets/${printTicket.id}/outputs`, {
      headers: printLeadHeaders,
      data: { goodQty: 2, wasteQty: 0 },
    });

    await loginAs(page, 'printlead');
    const printCard = await openReadyOrderCard(page, seeded.orderNo);
    await printCard.getByTestId('ticket-complete').click();
    const printModal = page.locator('.ant-modal');
    await printModal.getByRole('button', { name: /Confirm completion/i }).click();
    await expect(printModal).toBeHidden();

    const midOrder = await getOrder(request, 'sm', seeded.orderId);
    expect(midOrder.status).toBe('massProductionActive');

    const garmentLeadHeaders = await apiAs(request, 'garmentlead');
    await request.post(`/api/tickets/${garmentTicket.id}/outputs`, {
      headers: garmentLeadHeaders,
      data: { goodQty: 40, wasteQty: 0, size: 'S' },
    });
    await request.post(`/api/tickets/${garmentTicket.id}/outputs`, {
      headers: garmentLeadHeaders,
      data: { goodQty: 60, wasteQty: 0, size: 'M' },
    });

    await logout(page);
    await loginAs(page, 'garmentlead');
    const garmentCard = await openReadyOrderCard(page, seeded.orderNo);
    await garmentCard.getByTestId('ticket-complete').click();
    const garmentModal = page.locator('.ant-modal');
    await garmentModal.getByRole('button', { name: /Confirm completion/i }).click();
    await expect(garmentModal).toBeHidden();

    const doneOrder = await getOrder(request, 'sm', seeded.orderId);
    expect(doneOrder.status).toBe('productionCompleted');
  });
});
