import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { expect, test } from '@playwright/test';
import type { APIRequestContext, Page } from '@playwright/test';
import { apiAs, loginAs, logout, testPassword } from '../support/auth';
import { expectNoHorizontalScroll, expectProblem, expectTouchTarget, openNav, resetDb, seed } from '../support/helpers';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const proofFixturePath = path.resolve(__dirname, '../fixtures/proof.jpg');

function addDaysIso(days: number): string {
  return new Date(Date.now() + days * 86_400_000).toISOString().slice(0, 10);
}

async function selectOption(page: Page, testId: string, optionName: string | RegExp) {
  await page.getByTestId(testId).click();
  await page.getByRole('option', { name: optionName }).last().click();
}

async function getDesigner1Id(request: APIRequestContext, headers: Record<string, string>): Promise<string> {
  const response = await request.get('/api/users?role=Designer&isActive=true&pageSize=100', { headers });
  expect(response.status()).toBe(200);
  const body = await response.json() as { items: Array<{ id: string; userName: string }> };
  const designer = body.items.find((u) => u.userName === 'designer1');
  if (!designer) {
    throw new Error('Seeded user designer1 was not found.');
  }
  return designer.id;
}

async function uploadFixtureViaApi(
  request: APIRequestContext,
  headers: Record<string, string>,
): Promise<{ id: string }> {
  const buffer = fs.readFileSync(proofFixturePath);
  const response = await request.post('/api/files', {
    headers,
    multipart: {
      file: {
        name: 'proof.jpg',
        mimeType: 'image/jpeg',
        buffer,
      },
    },
  });
  expect(response.status()).toBe(201);
  return await response.json() as { id: string };
}

test.beforeEach(async ({ request }) => {
  await resetDb(request);
});

test('E2E-04-01 second manager routes order to designer @P04', async ({ page, request }) => {
  // E2E-04-01
  const seeded = await seed(request, 'order-pending-printing');
  const orderId = String(seeded.orderId);
  const orderNo = String(seeded.orderNo);

  await loginAs(page, 'sm');
  await page.goto(`/orders/${orderId}`);
  await expect(page.getByTestId('order-status-badge')).toContainText('Pending review');

  await page.getByTestId('action-start-design').click();
  await selectOption(page, 'start-design-designer', /designer1/i);
  await page.getByTestId('start-design-confirm').click();

  await expect(page.getByTestId('order-status-badge')).toContainText('Design in progress');

  await logout(page);
  await loginAs(page, 'designer1');
  await openNav(page);
  await page.getByTestId('nav-item-design-queue').click();
  await expect(page).toHaveURL(/\/design-queue$/);
  await expect(page.getByTestId('design-queue')).toContainText(orderNo);
  await expectNoHorizontalScroll(page);
});

test('E2E-04-02 designer uploads proof from queue @P04', async ({ page, request }) => {
  // E2E-04-02
  const seeded = await seed(request, 'order-pending-printing');
  const orderId = String(seeded.orderId);
  const orderNo = String(seeded.orderNo);
  const smHeaders = await apiAs(request, 'sm');
  const designer1Id = await getDesigner1Id(request, smHeaders);

  const startRes = await request.post(`/api/orders/${orderId}/actions/start-design`, {
    headers: smHeaders,
    data: { designerId: designer1Id },
  });
  expect(startRes.status()).toBe(200);

  await loginAs(page, 'designer1');
  await openNav(page);
  await page.getByTestId('nav-item-design-queue').click();
  await expect(page).toHaveURL(/\/design-queue$/);

  await page.getByTestId('design-queue').getByText(orderNo).click();
  await expect(page).toHaveURL(new RegExp(`/orders/${orderId}$`));

  await page.getByTestId('action-upload-proof').click();
  await page.getByTestId('proof-upload').setInputFiles(proofFixturePath);
  await expect(page.getByTestId('proof-upload-list')).toContainText('proof.jpg');
  await page.getByTestId('upload-proof-confirm').click();

  await expect(page.getByTestId('order-status-badge')).toContainText('Proof uploaded');
  const proofCard = page.getByTestId('proof-version-1');
  await expect(proofCard).toBeVisible();
  const thumb = proofCard.locator('img');
  await expect(thumb).toBeVisible();
  await expect(async () => {
    const loaded = await thumb.evaluate((img: HTMLImageElement) => img.complete && img.naturalWidth > 0);
    expect(loaded).toBe(true);
  }).toPass();

  await expectNoHorizontalScroll(page);
});

test('E2E-04-03 manager shares proof and logs approval @P04', async ({ page, request }) => {
  // E2E-04-03
  const seeded = await seed(request, 'order-pending-printing');
  const orderId = String(seeded.orderId);
  const smHeaders = await apiAs(request, 'sm');
  const designerHeaders = await apiAs(request, 'designer1');
  const designer1Id = await getDesigner1Id(request, smHeaders);

  const startRes = await request.post(`/api/orders/${orderId}/actions/start-design`, {
    headers: smHeaders,
    data: { designerId: designer1Id },
  });
  expect(startRes.status()).toBe(200);

  const uploaded = await uploadFixtureViaApi(request, designerHeaders);
  const proofRes = await request.post(`/api/orders/${orderId}/actions/upload-proof`, {
    headers: designerHeaders,
    data: { fileIds: [uploaded.id] },
  });
  expect(proofRes.status()).toBe(200);

  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);
  await expect(page.getByTestId('order-status-badge')).toContainText('Proof uploaded');

  const downloadPromise = page.waitForResponse(
    (res) => res.url().includes(`/api/files/${uploaded.id}`) && !res.url().includes('/thumbnail') && res.request().method() === 'GET',
  );
  await page.getByTestId('proof-version-1').getByTestId('proof-download').click();
  const downloadResponse = await downloadPromise;
  expect(downloadResponse.status()).toBe(200);

  await page.getByTestId('action-mark-proof-shared').click();
  await selectOption(page, 'share-channel', 'Telegram');
  await page.getByTestId('share-proof-confirm').click();
  await expect(page.getByTestId('order-status-badge')).toContainText('Awaiting design approval');

  await page.getByTestId('action-log-design-decision').click();
  await selectOption(page, 'decision-select', 'Approved');
  await page.getByTestId('decision-contact').fill('Ato Abebe');
  await page.getByTestId('decision-confirm').click();

  // P07 auto-start-sample immediately moves SampleRequired=true orders from DesignApproved to SampleInProduction.
  await expect(page.getByTestId('order-status-badge')).toContainText('Sample in production');
  await expect(page.getByTestId('proof-version-1').getByTestId('proof-approved-tag')).toBeVisible();

  const timeline = page.getByTestId('order-timeline');
  await expect(timeline).toContainText('Telegram');
  await expect(timeline).toContainText('Ato Abebe');
  await expectNoHorizontalScroll(page);
});

test('E2E-04-04 changes requested loops back and counts revision @P04', async ({ page, request }) => {
  // E2E-04-04
  const seeded = await seed(request, 'order-awaiting-design-approval');
  const orderId = String(seeded.orderId);

  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);

  await page.getByTestId('action-log-design-decision').click();
  await selectOption(page, 'decision-select', 'Changes requested');
  await page.getByTestId('decision-notes').fill('Bigger logo');
  await page.getByTestId('decision-confirm').click();

  await expect(page.getByTestId('order-status-badge')).toContainText('Design in progress');
  await expect(page.getByTestId('design-revisions')).toContainText('1');

  await logout(page);
  await loginAs(page, 'designer1');
  await openNav(page);
  await page.getByTestId('nav-item-design-queue').click();
  await expect(page.getByTestId('design-queue')).toContainText('Bigger logo');
  await expectNoHorizontalScroll(page);
});

test('E2E-04-05 second proof becomes version 2 @P04', async ({ page, request }) => {
  // E2E-04-05
  const seeded = await seed(request, 'order-awaiting-design-approval');
  const orderId = String(seeded.orderId);
  const fmHeaders = await apiAs(request, 'fm');

  const revisionRes = await request.post(`/api/orders/${orderId}/actions/log-design-decision`, {
    headers: fmHeaders,
    data: { decision: 'changesRequested', notes: 'Bigger logo' },
  });
  expect(revisionRes.status()).toBe(200);

  await loginAs(page, 'designer1');
  await page.goto(`/orders/${orderId}`);
  await page.getByTestId('action-upload-proof').click();
  await page.getByTestId('proof-upload').setInputFiles(proofFixturePath);
  await expect(page.getByTestId('proof-upload-list')).toContainText('proof.jpg');
  await page.getByTestId('upload-proof-confirm').click();

  await expect(page.getByTestId('proof-version-2')).toBeVisible();
  await expect(page.getByTestId('order-status-badge')).toContainText('Proof uploaded');

  await logout(page);
  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);

  await page.getByTestId('action-mark-proof-shared').click();
  await selectOption(page, 'share-channel', 'Telegram');
  await page.getByTestId('share-proof-confirm').click();
  await expect(page.getByTestId('order-status-badge')).toContainText('Awaiting design approval');

  await page.getByTestId('action-log-design-decision').click();
  await selectOption(page, 'decision-select', 'Approved');
  await page.getByTestId('decision-contact').fill('Ato Abebe');
  await page.getByTestId('decision-confirm').click();

  // P07 auto-start-sample immediately moves SampleRequired=true orders from DesignApproved to SampleInProduction.
  await expect(page.getByTestId('order-status-badge')).toContainText('Sample in production');
  await expect(page.getByTestId('proof-version-2').getByTestId('proof-approved-tag')).toBeVisible();
  await expect(page.getByTestId('proof-version-1').getByTestId('proof-approved-tag')).toHaveCount(0);
  await expectNoHorizontalScroll(page);
});

test('E2E-04-06 rejected design puts order on hold @P04', async ({ page, request }) => {
  // E2E-04-06
  const seeded = await seed(request, 'order-awaiting-design-approval');
  const orderId = String(seeded.orderId);

  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);

  await page.getByTestId('action-log-design-decision').click();
  await selectOption(page, 'decision-select', 'Rejected');
  await selectOption(page, 'decision-outcome', 'Put on hold');
  await page.getByTestId('decision-notes').fill('Client undecided');
  await page.getByTestId('decision-confirm').click();

  await expect(page.getByTestId('order-status-badge')).toContainText('On hold');
  await expectNoHorizontalScroll(page);
});

test('E2E-04-07 gate blocks skipping the decision @P04', async ({ page, request }) => {
  // E2E-04-07
  const seeded = await seed(request, 'order-awaiting-design-approval');
  const orderId = String(seeded.orderId);
  const fileId = String(seeded.fileId);
  const smHeaders = await apiAs(request, 'sm');

  const skipResponse = await request.post(`/api/orders/${orderId}/actions/upload-proof`, {
    headers: smHeaders,
    data: { fileIds: [fileId] },
  });
  await expectProblem(skipResponse, 409, 'ORDER_INVALID_TRANSITION');

  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);
  await expect(page.getByTestId('action-log-design-decision')).toBeVisible();
  await expect(page.getByTestId('action-upload-proof')).toHaveCount(0);
  await expect(page.getByTestId('action-mark-proof-shared')).toHaveCount(0);
  await expectNoHorizontalScroll(page);
});

test('E2E-04-08 deposit before design blocks start @P04', async ({ page, request }) => {
  // E2E-04-08
  const seeded = await seed(request, 'client-basic');
  const fmHeaders = await apiAs(request, 'fm');
  const smHeaders = await apiAs(request, 'sm');

  const createRes = await request.post('/api/orders', {
    headers: fmHeaders,
    data: {
      clientId: String(seeded.clientId),
      title: 'Deposit Gated Flyers',
      specifications: { description: 'Needs deposit first' },
      deadline: addDaysIso(7),
      paymentTerms: 'deposit',
      depositPercent: 50,
      depositGate: 'beforeDesign',
      lines: [{ kind: 'print', description: 'Flyer', quantity: 500, unit: 'sheet', unitPrice: 10 }],
    },
  });
  expect(createRes.status()).toBe(201);
  const created = await createRes.json() as { id: string };

  await loginAs(page, 'sm');
  await page.goto(`/orders/${created.id}`);
  await expect(page.getByTestId('action-start-design')).toBeDisabled();
  await expect(page.getByTestId('action-blocked-reason')).toContainText('Deposit must be received before design can begin.');

  const blockedRes = await request.post(`/api/orders/${created.id}/actions/start-design`, {
    headers: smHeaders,
    data: {},
  });
  await expectProblem(blockedRes, 409, 'ORDER_DEPOSIT_NOT_RECEIVED');

  await expect(page.getByTestId('order-status-badge')).toContainText('Pending review');
  await expectNoHorizontalScroll(page);
});

test('E2E-04-09 designer self-assigns unassigned order @P04', async ({ page, request }) => {
  // E2E-04-09
  const seeded = await seed(request, 'order-pending-printing');
  const orderId = String(seeded.orderId);
  const orderNo = String(seeded.orderNo);
  const smHeaders = await apiAs(request, 'sm');

  const startRes = await request.post(`/api/orders/${orderId}/actions/start-design`, {
    headers: smHeaders,
    data: {},
  });
  expect(startRes.status()).toBe(200);

  await loginAs(page, 'designer1');
  await openNav(page);
  await page.getByTestId('nav-item-design-queue').click();
  await expect(page).toHaveURL(/\/design-queue$/);

  await page.getByTestId('design-queue-tab-unassigned').click();
  await expect(page.getByTestId('design-queue')).toContainText(orderNo);
  const selfAssignBtn = page.getByTestId('self-assign').first();
  await expectTouchTarget(selfAssignBtn);
  await selfAssignBtn.click();
  await expect(page.getByTestId('self-assign')).toHaveCount(0);

  await page.getByTestId('design-queue-tab-mine').click();
  await expect(page.getByTestId('design-queue')).toContainText(orderNo);
  await expectNoHorizontalScroll(page);
});

test('E2E-04-10 oversized jpg is rejected @P04 @api', async ({ request }) => {
  // E2E-04-10
  const designerHeaders = await apiAs(request, 'designer1');
  const oversizedBuffer = Buffer.alloc(60 * 1024 * 1024);
  oversizedBuffer[0] = 0xff;
  oversizedBuffer[1] = 0xd8;
  oversizedBuffer[2] = 0xff;
  oversizedBuffer[3] = 0xe0;

  const response = await request.post('/api/files', {
    headers: designerHeaders,
    multipart: {
      file: {
        name: 'oversized.jpg',
        mimeType: 'image/jpeg',
        buffer: oversizedBuffer,
      },
    },
  });
  await expectProblem(response, 400, 'VALIDATION_FAILED');
});

test('E2E-04-11 designer uploads proof using phone file picker @P04', async ({ page, request }) => {
  // E2E-04-11
  const seeded = await seed(request, 'order-pending-printing');
  const orderId = String(seeded.orderId);
  const smHeaders = await apiAs(request, 'sm');
  const designer1Id = await getDesigner1Id(request, smHeaders);

  const startRes = await request.post(`/api/orders/${orderId}/actions/start-design`, {
    headers: smHeaders,
    data: { designerId: designer1Id },
  });
  expect(startRes.status()).toBe(200);

  await loginAs(page, 'designer1');
  await page.goto(`/orders/${orderId}`);

  await page.getByTestId('action-upload-proof').click();
  await page.getByTestId('proof-upload').setInputFiles(proofFixturePath);
  await expect(page.getByTestId('proof-upload-list')).toContainText('proof.jpg');
  await page.getByTestId('upload-proof-confirm').click();

  const proofCard = page.getByTestId('proof-version-1');
  await expect(proofCard).toBeVisible();
  const box = await proofCard.boundingBox();
  expect(box).not.toBeNull();
  expect(box!.x + box!.width).toBeLessThanOrEqual(page.viewportSize()!.width);

  await expectNoHorizontalScroll(page);
});

test("E2E-04-12 designer cannot upload to another designer's order @P04 @api", async ({ request }) => {
  // E2E-04-12
  const adminHeaders = await apiAs(request, 'admin');
  const createUserRes = await request.post('/api/users', {
    headers: adminHeaders,
    data: {
      userName: 'designer2',
      name: 'Designer Two',
      role: 'designer',
      floor: 1,
      password: testPassword,
    },
  });
  expect(createUserRes.status()).toBe(201);

  const seeded = await seed(request, 'order-pending-printing');
  const orderId = String(seeded.orderId);
  const smHeaders = await apiAs(request, 'sm');
  const designer1Id = await getDesigner1Id(request, smHeaders);

  const startRes = await request.post(`/api/orders/${orderId}/actions/start-design`, {
    headers: smHeaders,
    data: { designerId: designer1Id },
  });
  expect(startRes.status()).toBe(200);

  const designer2Headers = await apiAs(request, 'designer2');
  const uploaded = await uploadFixtureViaApi(request, designer2Headers);

  const uploadRes = await request.post(`/api/orders/${orderId}/actions/upload-proof`, {
    headers: designer2Headers,
    data: { fileIds: [uploaded.id] },
  });
  await expectProblem(uploadRes, 403, 'ORDER_NOT_ASSIGNED');

  const queueRes = await request.get('/api/design-queue?assignee=me', { headers: designer2Headers });
  expect(queueRes.status()).toBe(200);
  const queueItems = await queueRes.json() as Array<{ id: string }>;
  expect(queueItems.some((item) => item.id === orderId)).toBe(false);
});
