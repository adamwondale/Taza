import { expect, test } from '@playwright/test';
import type { APIRequestContext, Locator, Page } from '@playwright/test';
import { apiAs, loginAs, logout } from '../support/auth';
import { expectNoHorizontalScroll, resetDb, seed } from '../support/helpers';

const TINY_PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
  'base64',
);

const MONEY_TEXT_REGEX = /\bETB\b|\bBirr\b|\bBr\.?\b|\bብር\b/i;
const FORBIDDEN_MONEY_KEYS = [
  'unitprice',
  'linetotal',
  'subtotal',
  'discount',
  'totalamount',
  'standardcost',
  'price',
  'cost',
  'amount',
];

async function selectDropdownOption(page: Page, trigger: Locator, optionText: string | RegExp) {
  await trigger.click();
  const dropdown = page.locator('.ant-select-dropdown:not(.ant-select-dropdown-hidden)');
  await expect(dropdown).toHaveCount(1);
  const option = dropdown.locator('.ant-select-item-option').filter({ hasText: optionText }).first();
  await expect(option).toBeVisible();
  await option.click();
  await expect(dropdown).toHaveCount(0);
}

async function uploadTestFileViaApi(
  request: APIRequestContext,
  role: 'designer1' | 'printop' | 'garmentop' | 'fm' | 'sm',
  fileName: string,
): Promise<string> {
  const headers = await apiAs(request, role);
  const res = await request.post('/api/files', {
    headers,
    multipart: {
      file: {
        name: fileName,
        mimeType: 'image/png',
        buffer: TINY_PNG,
      },
    },
  });
  expect(res.status()).toBe(201);
  const body = (await res.json()) as { id: string };
  return body.id;
}

async function createOrderViaApi(
  request: APIRequestContext,
  clientId: string,
  title: string,
  options: {
    kind: 'printing' | 'garment';
    sampleRequired?: boolean;
  },
): Promise<{ id: string; rowVersion: number }> {
  const fmHeaders = await apiAs(request, 'fm');
  const deadline = new Date(Date.now() + 7 * 86_400_000).toISOString().slice(0, 10);
  const res = await request.post('/api/orders', {
    headers: fmHeaders,
    data: {
      clientId,
      title,
      specifications: { description: `${title} specs` },
      deadline,
      priority: 'normal',
      sampleRequired: options.sampleRequired ?? true,
      paymentTerms: 'onDelivery',
      depositPercent: 0,
      depositGate: 'beforeProduction',
      discount: 0,
      lines: [
        options.kind === 'printing'
          ? {
              kind: 'print',
              description: `${title} banner`,
              quantity: 10,
              unit: 'pcs',
              unitPrice: 500,
            }
          : {
              kind: 'garment',
              description: `${title} shirts`,
              quantity: 20,
              unit: 'pcs',
              unitPrice: 350,
              sizeBreakdown: { M: 10, L: 10 },
            },
      ],
    },
  });
  expect(res.status()).toBe(201);
  const body = (await res.json()) as { id: string; rowVersion: number };
  return body;
}

async function advanceOrderToAwaitingDesignApprovalViaApi(
  request: APIRequestContext,
  orderId: string,
): Promise<number> {
  const smHeaders = await apiAs(request, 'sm');
  const designerHeaders = await apiAs(request, 'designer1');
  const fmHeaders = await apiAs(request, 'fm');

  const usersRes = await request.get('/api/users?role=Designer&pageSize=100', { headers: smHeaders });
  expect(usersRes.status()).toBe(200);
  const usersBody = (await usersRes.json()) as { items: Array<{ id: string; userName: string }> };
  const designer1 = usersBody.items.find((u) => u.userName === 'designer1');
  expect(designer1).toBeTruthy();

  const startRes = await request.post(`/api/orders/${orderId}/actions/start-design`, {
    headers: smHeaders,
    data: { designerId: designer1!.id },
  });
  expect(startRes.status()).toBe(200);

  const fileId = await uploadTestFileViaApi(request, 'designer1', 'proof-e2e.png');
  const uploadRes = await request.post(`/api/orders/${orderId}/actions/upload-proof`, {
    headers: designerHeaders,
    data: { fileIds: [fileId] },
  });
  expect(uploadRes.status()).toBe(200);

  const shareRes = await request.post(`/api/orders/${orderId}/actions/mark-proof-shared`, {
    headers: fmHeaders,
    data: { channel: 'telegram' },
  });
  expect(shareRes.status()).toBe(200);
  const order = (await shareRes.json()) as { rowVersion: number };
  return order.rowVersion;
}

async function approveDesignViaApi(request: APIRequestContext, orderId: string): Promise<void> {
  const fmHeaders = await apiAs(request, 'fm');
  const res = await request.post(`/api/orders/${orderId}/actions/log-design-decision`, {
    headers: fmHeaders,
    data: { decision: 'approved', clientContact: 'Test Contact', notes: 'Approved for sample' },
  });
  expect(res.status()).toBe(200);
}

async function assignTicketViaApi(
  request: APIRequestContext,
  leadRole: 'printlead' | 'garmentlead',
  ticketId: string,
  operatorUserName: 'printop' | 'garmentop',
): Promise<void> {
  const smHeaders = await apiAs(request, 'sm');
  const usersRes = await request.get('/api/users?pageSize=100', { headers: smHeaders });
  expect(usersRes.status()).toBe(200);
  const usersBody = (await usersRes.json()) as { items: Array<{ id: string; userName: string }> };
  const operator = usersBody.items.find((u) => u.userName === operatorUserName);
  expect(operator).toBeTruthy();

  const leadHeaders = await apiAs(request, leadRole);
  const assignRes = await request.post(`/api/tickets/${ticketId}/assign`, {
    headers: leadHeaders,
    data: { userIds: [operator!.id] },
  });
  expect(assignRes.status()).toBe(200);
}

async function advanceOrderToSampleReadyViaApi(
  request: APIRequestContext,
  orderId: string,
  ticketId: string,
  leadRole: 'printlead' | 'garmentlead',
  operatorRole: 'printop' | 'garmentop',
): Promise<void> {
  await assignTicketViaApi(request, leadRole, ticketId, operatorRole);
  const opHeaders = await apiAs(request, operatorRole);
  const photoId = await uploadTestFileViaApi(request, operatorRole, 'sample-ready.png');
  const readyRes = await request.post(`/api/tickets/${ticketId}/mark-sample-ready`, {
    headers: opHeaders,
    data: { photoFileIds: [photoId] },
  });
  expect(readyRes.status()).toBe(200);
  const fmHeaders = await apiAs(request, 'fm');
  const orderRes = await request.get(`/api/orders/${orderId}`, { headers: fmHeaders });
  expect(orderRes.status()).toBe(200);
  const order = (await orderRes.json()) as { status: string };
  expect(order.status).toBe('sampleReady');
}

async function advanceOrderToAwaitingSampleApprovalViaApi(
  request: APIRequestContext,
  orderId: string,
  ticketId: string,
  leadRole: 'printlead' | 'garmentlead',
  operatorRole: 'printop' | 'garmentop',
): Promise<void> {
  await advanceOrderToSampleReadyViaApi(request, orderId, ticketId, leadRole, operatorRole);
  const fmHeaders = await apiAs(request, 'fm');
  const presentRes = await request.post(`/api/orders/${orderId}/actions/mark-sample-presented`, {
    headers: fmHeaders,
    data: {},
  });
  expect(presentRes.status()).toBe(200);
}

test.beforeEach(async ({ request }) => {
  await resetDb(request);
});

test('E2E-07-01 AT-05 garment design approval opens a 6th-floor ticket only @P07 @floor', async ({ page, request }) => {
  // E2E-07-01
  const clientSeed = await seed(request, 'client-basic');
  const order = await createOrderViaApi(request, String(clientSeed.clientId), 'AT-05 Garment Order', {
    kind: 'garment',
    sampleRequired: true,
  });
  await advanceOrderToAwaitingDesignApprovalViaApi(request, order.id);

  await loginAs(page, 'fm');
  await page.goto(`/orders/${order.id}`);
  await page.getByTestId('action-log-design-decision').click();
  await selectDropdownOption(page, page.getByTestId('decision-select'), /Approved/i);
  await page.getByTestId('decision-confirm').click();
  await expect(page.getByTestId('order-status-badge')).toContainText(/Sample in production/i);
  await expectNoHorizontalScroll(page);

  await logout(page);
  await loginAs(page, 'garmentlead');
  await page.goto('/floor');
  await expect(page.getByTestId('floor-queue')).toBeVisible();
  await expect(page.getByTestId('ticket-card')).toHaveCount(1);
  await expect(page.getByTestId('ticket-card').first()).toContainText('AT-05 Garment Order');
  await expectNoHorizontalScroll(page);

  await logout(page);
  await loginAs(page, 'printlead');
  await page.goto('/floor');
  await expect(page.getByTestId('floor-queue')).toBeVisible();
  await expect(page.getByTestId('ticket-card')).toHaveCount(0);
  await expectNoHorizontalScroll(page);
});

test('E2E-07-02 printing sample routed to 2nd floor @P07 @floor', async ({ page, request }) => {
  // E2E-07-02
  const seeded = await seed(request, 'order-awaiting-design-approval');
  const orderId = String(seeded.orderId);

  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);
  await page.getByTestId('action-log-design-decision').click();
  await selectDropdownOption(page, page.getByTestId('decision-select'), /Approved/i);
  await page.getByTestId('decision-confirm').click();
  await expect(page.getByTestId('order-status-badge')).toContainText(/Sample in production/i);

  await logout(page);
  await loginAs(page, 'printlead');
  await page.goto('/floor');
  await expect(page.getByTestId('ticket-card')).toHaveCount(1);
  await expect(page.getByTestId('ticket-card').first()).toContainText(/Floor 2/i);
  await expectNoHorizontalScroll(page);

  await logout(page);
  await loginAs(page, 'garmentlead');
  await page.goto('/floor');
  await expect(page.getByTestId('ticket-card')).toHaveCount(0);
  await expectNoHorizontalScroll(page);
});

test('E2E-07-03 lead assigns operator who completes sample with photo @P07 @floor', async ({ page, request }) => {
  // E2E-07-03
  const seeded = await seed(request, 'order-design-approved-printing');
  const orderId = String(seeded.orderId);

  await loginAs(page, 'printlead');
  await page.goto('/floor');
  const card = page.getByTestId('ticket-card').first();
  await expect(card).toBeVisible();
  await card.getByTestId('ticket-assign').click();
  const modal = page.locator('.ant-modal:visible');
  await expect(modal).toBeVisible();
  await modal.locator('.ant-select').click();
  const dropdown = page.locator('.ant-select-dropdown:not(.ant-select-dropdown-hidden)');
  await expect(dropdown).toHaveCount(1);
  await dropdown.locator('.ant-select-item-option').filter({ hasText: /Print Operator/i }).first().click();
  await page.keyboard.press('Escape');
  await expect(dropdown).toHaveCount(0);
  await modal.getByRole('button', { name: /Assign|Save|Confirm/i }).click();
  await expect(card).toContainText(/Print Operator|printop/i);
  await expectNoHorizontalScroll(page);

  await logout(page);
  await loginAs(page, 'printop');
  await page.goto('/floor');
  const opCard = page.getByTestId('ticket-card').first();
  await expect(opCard).toBeVisible();
  await opCard.getByTestId('ticket-start').click();
  await expect(opCard).toContainText(/In progress/i);

  await opCard.getByTestId('sample-photo-input').setInputFiles({
    name: 'sample-proof.png',
    mimeType: 'image/png',
    buffer: TINY_PNG,
  });
  await expect(opCard.getByTestId('sample-photos').locator('img')).toHaveCount(1);

  await opCard.getByTestId('ticket-mark-ready').click();
  await expect(opCard).toContainText(/Ready/i);
  await expectNoHorizontalScroll(page);

  await logout(page);
  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);
  await expect(page.getByTestId('order-status-badge')).toContainText(/Sample ready/i);

  const fmHeaders = await apiAs(request, 'fm');
  const notifRes = await request.get('/api/notifications', { headers: fmHeaders });
  expect(notifRes.status()).toBe(200);
  const notifBody = (await notifRes.json()) as { items?: Array<{ title: string }>; } | Array<{ title: string }>;
  const notifications = Array.isArray(notifBody) ? notifBody : (notifBody.items ?? []);
  expect(notifications.some((n) => /Sample ready/i.test(n.title))).toBe(true);
});

test('E2E-07-04 sample ready without photo is blocked @P07 @floor', async ({ page, request }) => {
  // E2E-07-04
  const seeded = await seed(request, 'order-design-approved-printing');
  const ticketId = String(seeded.ticketId);
  await assignTicketViaApi(request, 'printlead', ticketId, 'printop');

  await loginAs(page, 'printop');
  await page.goto('/floor');
  const card = page.getByTestId('ticket-card').first();
  await expect(card).toBeVisible();
  await card.getByTestId('ticket-mark-ready').click();
  await expect(page.getByText(/sample photo/i).first()).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('E2E-07-05 pause requires reason @P07 @floor', async ({ page, request }) => {
  // E2E-07-05
  const seeded = await seed(request, 'order-design-approved-printing');
  const ticketId = String(seeded.ticketId);
  await assignTicketViaApi(request, 'printlead', ticketId, 'printop');

  await loginAs(page, 'printop');
  await page.goto('/floor');
  const card = page.getByTestId('ticket-card').first();
  await expect(card).toBeVisible();
  await card.getByTestId('ticket-pause').click();
  const modal = page.locator('.ant-modal:visible');
  await expect(modal).toBeVisible();
  await modal.getByTestId('pause-reason').getByRole('button', { name: /Machine breakdown/i }).click();
  await modal.getByRole('button', { name: /Confirm|Pause/i }).last().click();
  await expect(card).toContainText(/Paused/i);
  await expect(card).toContainText(/Machine breakdown/i);
  await expectNoHorizontalScroll(page);
});

test('E2E-07-06 manager presents sample and client approves @P07', async ({ page, request }) => {
  // E2E-07-06
  const seeded = await seed(request, 'order-design-approved-printing');
  const orderId = String(seeded.orderId);
  const ticketId = String(seeded.ticketId);
  await advanceOrderToSampleReadyViaApi(request, orderId, ticketId, 'printlead', 'printop');

  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);
  await page.getByTestId('action-mark-sample-presented').click();
  await expect(page.getByTestId('order-status-badge')).toContainText(/Awaiting sample approval/i);

  await page.getByTestId('action-log-sample-decision').click();
  const modal = page.locator('.ant-modal:visible');
  await expect(modal).toBeVisible();
  await selectDropdownOption(page, modal.getByTestId('decision-select'), /Approved/i);
  await modal.getByTestId('decision-confirm').click();
  await expect(page.getByTestId('order-status-badge')).toContainText(/Sample approved/i);
  await expectNoHorizontalScroll(page);
});

test('E2E-07-07 sample changes reopen a sample ticket @P07', async ({ page, request }) => {
  // E2E-07-07
  const seeded = await seed(request, 'order-design-approved-printing');
  const orderId = String(seeded.orderId);
  const ticketId = String(seeded.ticketId);
  await advanceOrderToAwaitingSampleApprovalViaApi(request, orderId, ticketId, 'printlead', 'printop');

  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);
  await page.getByTestId('action-log-sample-decision').click();
  const modal = page.locator('.ant-modal:visible');
  await expect(modal).toBeVisible();
  await selectDropdownOption(page, modal.getByTestId('decision-select'), /Changes requested/i);
  await expect(modal.getByTestId('decision-scope')).toBeVisible();
  await modal.getByTestId('decision-scope').getByText(/Sample/i).first().click();
  await modal.getByTestId('decision-notes').fill('Darker ink');
  await modal.getByTestId('decision-confirm').click();

  await expect(page.getByTestId('order-status-badge')).toContainText(/Sample in production/i);
  await expect(page.getByTestId('sample-revisions')).toContainText('1');
  await expectNoHorizontalScroll(page);

  await logout(page);
  await loginAs(page, 'printlead');
  await page.goto('/floor');
  const activeCard = page.getByTestId('ticket-card').filter({ hasText: 'Darker ink' }).first();
  await expect(activeCard).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('E2E-07-08 design-scope changes return to design @P07', async ({ page, request }) => {
  // E2E-07-08
  const seeded = await seed(request, 'order-design-approved-printing');
  const orderId = String(seeded.orderId);
  const ticketId = String(seeded.ticketId);
  await advanceOrderToAwaitingSampleApprovalViaApi(request, orderId, ticketId, 'printlead', 'printop');

  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);
  await page.getByTestId('action-log-sample-decision').click();
  const modal = page.locator('.ant-modal:visible');
  await expect(modal).toBeVisible();
  await selectDropdownOption(page, modal.getByTestId('decision-select'), /Changes requested/i);
  await expect(modal.getByTestId('decision-scope')).toBeVisible();
  await modal.getByTestId('decision-scope').getByText(/Design/i).first().click();
  await modal.getByTestId('decision-notes').fill('Fix layout alignment');
  await modal.getByTestId('decision-confirm').click();

  await expect(page.getByTestId('order-status-badge')).toContainText(/Design in progress/i);
  await expectNoHorizontalScroll(page);

  await logout(page);
  await loginAs(page, 'designer1');
  await page.goto('/design-queue');
  await expect(page.getByText(/Banner Sample Printing/i).first()).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('E2E-07-09 AT-03 gate blocks mass production @P07 @api', async ({ page, request }) => {
  // E2E-07-09
  const seeded = await seed(request, 'order-design-approved-printing');
  const orderId = String(seeded.orderId);
  const ticketId = String(seeded.ticketId);
  await advanceOrderToAwaitingSampleApprovalViaApi(request, orderId, ticketId, 'printlead', 'printop');

  const smHeaders = await apiAs(request, 'sm');
  const blockedRes = await request.post(`/api/orders/${orderId}/actions/authorize-mass-production`, {
    headers: smHeaders,
    data: {},
  });
  expect(blockedRes.status()).toBe(409);
  const problem = (await blockedRes.json()) as { code?: string };
  expect(problem.code).toBe('ORDER_INVALID_TRANSITION');

  await loginAs(page, 'sm');
  await page.goto(`/orders/${orderId}`);
  await expect(page.getByTestId('order-status-badge')).toContainText(/Awaiting sample approval/i);
  await expect(page.getByTestId('action-authorize-mass-production')).toHaveCount(0);
  await expectNoHorizontalScroll(page);
});

test('E2E-07-10 second manager skips sample for repeat order @P07', async ({ page, request }) => {
  // E2E-07-10
  const clientSeed = await seed(request, 'client-basic');
  const order = await createOrderViaApi(request, String(clientSeed.clientId), 'Repeat Order No Sample', {
    kind: 'printing',
    sampleRequired: false,
  });
  await advanceOrderToAwaitingDesignApprovalViaApi(request, order.id);
  await approveDesignViaApi(request, order.id);

  await loginAs(page, 'sm');
  await page.goto(`/orders/${order.id}`);
  await expect(page.getByTestId('order-status-badge')).toContainText(/Design approved/i);
  await page.getByTestId('action-skip-sample').click();
  const modal = page.locator('.ant-modal:visible');
  await expect(modal).toBeVisible();
  await modal.getByTestId('reason-input').fill('Repeat order');
  await modal.getByTestId('reason-confirm').click();

  await expect(page.getByTestId('order-status-badge')).toContainText(/Sample approved/i);
  await expect(page.getByTestId('order-timeline')).toContainText('Sample waived: Repeat order');
  await expectNoHorizontalScroll(page);
});

test('E2E-07-11 floor ticket shows no prices @P07 @floor', async ({ page, request }) => {
  // E2E-07-11
  const seeded = await seed(request, 'order-design-approved-printing');
  const ticketId = String(seeded.ticketId);
  await assignTicketViaApi(request, 'printlead', ticketId, 'printop');

  const opHeaders = await apiAs(request, 'printop');
  const res = await request.get(`/api/tickets/${ticketId}`, { headers: opHeaders });
  expect(res.status()).toBe(200);
  const ticketJson = (await res.json()) as Record<string, unknown>;
  for (const key of Object.keys(ticketJson)) {
    const lower = key.toLowerCase();
    for (const forbidden of FORBIDDEN_MONEY_KEYS) {
      expect(lower).not.toContain(forbidden);
    }
  }

  await loginAs(page, 'printop');
  await page.goto('/floor');
  await expect(page.getByTestId('ticket-card').first()).toBeVisible();
  const text = (await page.locator('main').innerText()) ?? '';
  expect(text).not.toMatch(MONEY_TEXT_REGEX);
  await expectNoHorizontalScroll(page);
});

test('E2E-07-12 floor screens fit small phones @P07 @floor', async ({ page, request }) => {
  // E2E-07-12
  const seeded = await seed(request, 'order-design-approved-printing');
  const ticketId = String(seeded.ticketId);
  await assignTicketViaApi(request, 'printlead', ticketId, 'printop');

  await loginAs(page, 'printop');
  await page.goto('/floor');
  await expect(page.getByTestId('floor-queue')).toBeVisible();
  const cards = page.getByTestId('ticket-card');
  await expect(cards).toHaveCount(1);

  const card = cards.first();
  const photoInput = card.getByTestId('sample-photo-input');
  await expect(photoInput).toHaveAttribute('capture', 'environment');

  const startBox = await card.getByTestId('ticket-start').boundingBox();
  const pauseBox = await card.getByTestId('ticket-pause').boundingBox();
  const readyBox = await card.getByTestId('ticket-mark-ready').boundingBox();
  expect(startBox?.height ?? 0).toBeGreaterThanOrEqual(44);
  expect(pauseBox?.height ?? 0).toBeGreaterThanOrEqual(44);
  expect(readyBox?.height ?? 0).toBeGreaterThanOrEqual(44);

  await expectNoHorizontalScroll(page);
});

test('E2E-07-13 mixed order opens a sample ticket on each floor @P07 @floor', async ({ page, request }) => {
  // E2E-07-13
  const seeded = await seed(request, 'order-design-approved-mixed');
  const orderId = String(seeded.orderId);
  const printTicketId = String(seeded.printTicketId);
  const garmentTicketId = String(seeded.garmentTicketId);

  await loginAs(page, 'printlead');
  await page.goto('/floor');
  await expect(page.getByTestId('ticket-card')).toHaveCount(1);
  await expect(page.getByTestId('ticket-card').first()).toContainText(/Banner/i);

  await logout(page);
  await loginAs(page, 'garmentlead');
  await page.goto('/floor');
  await expect(page.getByTestId('ticket-card')).toHaveCount(1);
  await expect(page.getByTestId('ticket-card').first()).toContainText(/T-shirt/i);

  await assignTicketViaApi(request, 'printlead', printTicketId, 'printop');
  await assignTicketViaApi(request, 'garmentlead', garmentTicketId, 'garmentop');

  const printPhotoId = await uploadTestFileViaApi(request, 'printop', 'banner-sample.png');
  const printOpHeaders = await apiAs(request, 'printop');
  const printReadyRes = await request.post(`/api/tickets/${printTicketId}/mark-sample-ready`, {
    headers: printOpHeaders,
    data: { photoFileIds: [printPhotoId] },
  });
  expect(printReadyRes.status()).toBe(200);

  const fmHeaders = await apiAs(request, 'fm');
  const midOrderRes = await request.get(`/api/orders/${orderId}`, { headers: fmHeaders });
  expect(midOrderRes.status()).toBe(200);
  const midOrder = (await midOrderRes.json()) as { status: string };
  expect(midOrder.status).toBe('sampleInProduction');

  const garmentPhotoId = await uploadTestFileViaApi(request, 'garmentop', 'tshirt-sample.png');
  const garmentOpHeaders = await apiAs(request, 'garmentop');
  const garmentReadyRes = await request.post(`/api/tickets/${garmentTicketId}/mark-sample-ready`, {
    headers: garmentOpHeaders,
    data: { photoFileIds: [garmentPhotoId] },
  });
  expect(garmentReadyRes.status()).toBe(200);

  await logout(page);
  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);
  await expect(page.getByTestId('order-status-badge')).toContainText(/Sample ready/i);
  await expectNoHorizontalScroll(page);
});
