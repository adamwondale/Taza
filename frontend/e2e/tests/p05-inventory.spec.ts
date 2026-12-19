import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { expect, test } from '@playwright/test';
import type { Locator, Page } from '@playwright/test';
import { apiAs, loginAs, logout } from '../support/auth';
import { expectNoHorizontalScroll, expectProblem, expectTouchTarget, openNav, resetDb, seed } from '../support/helpers';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const photoFixturePath = path.resolve(__dirname, '../fixtures/proof.jpg');

function balanceItems(page: Page): Locator {
  return page.getByTestId('stock-balance-row').or(page.getByTestId('stock-balance-card'));
}

async function openStockPage(page: Page) {
  await openNav(page);
  await page.getByTestId('nav-item-stock').click();
  await expect(page).toHaveURL(/\/stock$/);
}

async function selectOption(page: Page, testId: string, optionName: string | RegExp) {
  await page.getByTestId(testId).click();
  const visibleDropdowns = page.locator('.ant-select-dropdown:not(.ant-select-dropdown-hidden)');
  await expect(visibleDropdowns).toHaveCount(1);
  const option = visibleDropdowns.locator('.ant-select-item-option').filter({ hasText: optionName }).first();
  await expect(option).toBeVisible();
  await option.click();
  await expect(visibleDropdowns).toHaveCount(0);
}

test.beforeEach(async ({ request }) => {
  await resetDb(request);
});

test('E2E-05-01 print lead records stock in @P05 @floor', async ({ page, request }) => {
  // E2E-05-01
  await seed(request, 'items-basic');
  const smHeaders = await apiAs(request, 'sm');
  const supplierRes = await request.post('/api/suppliers', {
    headers: smHeaders,
    data: { name: 'Addis Paper Supply', phone: '0911223344' },
  });
  expect(supplierRes.status()).toBe(201);

  await loginAs(page, 'printlead');
  await openStockPage(page);

  await page.getByTestId('stock-in').click();
  const drawer = page.getByTestId('stock-in-drawer');
  await expect(drawer).toBeVisible();

  await selectOption(page, 'stock-in-item', /PAPER-A4-80/i);
  await selectOption(page, 'stock-in-location', /STORE_2F/i);
  await drawer.getByTestId('stock-in-quantity').fill('1200');
  await drawer.getByTestId('stock-in-reference').fill('INV-001');
  await drawer.getByTestId('stock-in-submit').click();

  await expect(drawer).toBeHidden();
  const row = balanceItems(page).filter({ hasText: 'PAPER-A4-80' }).filter({ hasText: 'STORE_2F' }).first();
  await expect(row).toContainText('1200');
  await expect(row.getByTestId('stock-state-tag')).toContainText('Ok');
  await expectNoHorizontalScroll(page);
});

test('E2E-05-02 balances derive from ledger @P05', async ({ page, request }) => {
  // E2E-05-02
  const seeded = await seed(request, 'stock-paper-1200');
  const paperId = String(seeded.paperId);
  const smHeaders = await apiAs(request, 'sm');

  const countRes = await request.post('/api/stock/counts', {
    headers: smHeaders,
    data: {
      locationCode: 'STORE_2F',
      lines: [{ itemId: paperId, countedQty: 1000, reason: 'Physical adjustment' }],
    },
  });
  expect(countRes.status()).toBe(201);

  await loginAs(page, 'sm');
  await openStockPage(page);

  const row = balanceItems(page).filter({ hasText: 'PAPER-A4-80' }).filter({ hasText: 'STORE_2F' }).first();
  await expect(row).toContainText('1000');

  await page.getByTestId('stock-tab-movements').click();
  const history = page.getByTestId('movement-history');
  await expect(history).toBeVisible();
  await expect(history).toContainText('PAPER-A4-80');
  await expect(history).toContainText('+1200');
  await expect(history).toContainText('-200');
  await expect(history).toContainText(/Stock in/i);
  await expect(history).toContainText(/Adjustment/i);
  await expectNoHorizontalScroll(page);
});

test('E2E-05-03 damage needs approval before stock changes @P05', async ({ page, request }) => {
  // E2E-05-03
  await seed(request, 'stock-paper-1200');

  await loginAs(page, 'printlead');
  await openStockPage(page);

  await page.getByTestId('damage-request').click();
  const drawer = page.getByTestId('damage-request-drawer');
  await expect(drawer).toBeVisible();

  await selectOption(page, 'damage-item', /PAPER-A4-80/i);
  await selectOption(page, 'damage-location', /STORE_2F/i);
  await drawer.getByTestId('damage-quantity').fill('50');
  await drawer.getByTestId('damage-reason').fill('Water leak');
  await drawer.getByTestId('damage-photo-input').setInputFiles(photoFixturePath);
  await expect(drawer.getByTestId('damage-photo-status')).toBeVisible();
  await drawer.getByTestId('damage-submit').click();

  await expect(drawer).toBeHidden();
  const rowBefore = balanceItems(page).filter({ hasText: 'PAPER-A4-80' }).filter({ hasText: 'STORE_2F' }).first();
  await expect(rowBefore).toContainText('1200');

  await logout(page);
  await loginAs(page, 'sm');
  await openStockPage(page);

  await page.getByTestId('stock-tab-damage-approvals').click();
  const approvals = page.getByTestId('damage-approvals');
  await expect(approvals).toContainText('PAPER-A4-80');
  await expect(approvals).toContainText('Water leak');
  await approvals.getByTestId('damage-approve').first().click();

  await page.getByTestId('stock-tab-balances').click();
  const rowAfter = balanceItems(page).filter({ hasText: 'PAPER-A4-80' }).filter({ hasText: 'STORE_2F' }).first();
  await expect(rowAfter).toContainText('1150');
  await expectNoHorizontalScroll(page);
});

test('E2E-05-04 rejected damage leaves stock unchanged @P05', async ({ page, request }) => {
  // E2E-05-04
  await seed(request, 'stock-paper-1200');

  await loginAs(page, 'printlead');
  await openStockPage(page);

  await page.getByTestId('damage-request').click();
  const drawer = page.getByTestId('damage-request-drawer');
  await selectOption(page, 'damage-item', /PAPER-A4-80/i);
  await selectOption(page, 'damage-location', /STORE_2F/i);
  await drawer.getByTestId('damage-quantity').fill('50');
  await drawer.getByTestId('damage-reason').fill('Bent corner');
  await drawer.getByTestId('damage-photo-input').setInputFiles(photoFixturePath);
  await expect(drawer.getByTestId('damage-photo-status')).toBeVisible();
  await drawer.getByTestId('damage-submit').click();
  await expect(drawer).toBeHidden();

  await logout(page);
  await loginAs(page, 'sm');
  await openStockPage(page);

  await page.getByTestId('stock-tab-damage-approvals').click();
  const approvals = page.getByTestId('damage-approvals');
  await expect(approvals).toContainText('Bent corner');
  await approvals.getByTestId('damage-reject').first().click();

  await page.getByTestId('stock-tab-balances').click();
  const rowAfter = balanceItems(page).filter({ hasText: 'PAPER-A4-80' }).filter({ hasText: 'STORE_2F' }).first();
  await expect(rowAfter).toContainText('1200');
  await expectNoHorizontalScroll(page);
});

test('E2E-05-05 stock never goes negative @P05 @api', async ({ request }) => {
  // E2E-05-05
  const seeded = await seed(request, 'stock-paper-1200');
  const paperId = String(seeded.paperId);
  const smHeaders = await apiAs(request, 'sm');

  const countRes = await request.post('/api/stock/counts', {
    headers: smHeaders,
    data: {
      locationCode: 'STORE_2F',
      lines: [{ itemId: paperId, countedQty: -5, reason: 'Bad count' }],
    },
  });
  await expectProblem(countRes, 409, 'STOCK_NEGATIVE_NOT_ALLOWED');

  const balancesRes = await request.get('/api/stock?location=STORE_2F', { headers: smHeaders });
  expect(balancesRes.status()).toBe(200);
  const balances = await balancesRes.json() as Array<{ itemId: string; onHand: number }>;
  const paperBalance = balances.find((b) => b.itemId === paperId);
  expect(paperBalance?.onHand).toBe(1200);
});

test('E2E-05-06 transfer between stores needs receipt @P05', async ({ page, request }) => {
  // E2E-05-06
  const seeded = await seed(request, 'items-basic');
  const fabricId = String(seeded.fabricId);
  const smHeaders = await apiAs(request, 'sm');

  const stockInRes = await request.post('/api/stock/in', {
    headers: smHeaders,
    data: {
      itemId: fabricId,
      locationCode: 'STORE_6F',
      quantity: 300,
      unitCost: 350,
      reference: 'FAB-001',
    },
  });
  expect(stockInRes.status()).toBe(201);

  await loginAs(page, 'sm');
  await openStockPage(page);

  await page.getByTestId('stock-transfer').click();
  const drawer = page.getByTestId('stock-transfer-drawer');
  await expect(drawer).toBeVisible();

  await selectOption(page, 'transfer-item', /FABRIC-COTTON/i);
  await selectOption(page, 'transfer-from', /STORE_6F/i);
  await selectOption(page, 'transfer-to', /STORE_2F/i);
  await drawer.getByTestId('transfer-quantity').fill('100');
  await drawer.getByTestId('transfer-submit').click();
  await expect(drawer).toBeHidden();

  const row6F = balanceItems(page).filter({ hasText: 'FABRIC-COTTON' }).filter({ hasText: 'STORE_6F' }).first();
  await expect(row6F).toContainText('200');
  const row2FBefore = balanceItems(page).filter({ hasText: 'FABRIC-COTTON' }).filter({ hasText: 'STORE_2F' });
  const beforeCount = await row2FBefore.count();
  if (beforeCount > 0) {
    await expect(row2FBefore.first()).toContainText('0');
  }

  await logout(page);
  await loginAs(page, 'printlead');
  await openStockPage(page);

  await page.getByTestId('stock-tab-transfers').click();
  await page.getByTestId('transfer-receive').first().click();

  await page.getByTestId('stock-tab-balances').click();
  const row2FAfter = balanceItems(page).filter({ hasText: 'FABRIC-COTTON' }).filter({ hasText: 'STORE_2F' }).first();
  await expect(row2FAfter).toContainText('100');
  await expectNoHorizontalScroll(page);
});

async function createAndApproveDamageViaApi(
  request: Parameters<typeof apiAs>[0],
  paperId: string,
  quantity: number,
  reason: string,
) {
  const smHeaders = await apiAs(request, 'sm');
  const leadHeaders = await apiAs(request, 'printlead');
  const fs = await import('node:fs');
  const buffer = fs.readFileSync(photoFixturePath);

  const fileRes = await request.post('/api/files', {
    headers: leadHeaders,
    multipart: {
      file: { name: 'damage.jpg', mimeType: 'image/jpeg', buffer },
    },
  });
  expect(fileRes.status()).toBe(201);
  const fileBody = await fileRes.json() as { id: string };

  const dmgRes = await request.post('/api/stock/damage-requests', {
    headers: leadHeaders,
    data: {
      itemId: paperId,
      locationCode: 'STORE_2F',
      quantity,
      reason,
      photoFileId: fileBody.id,
    },
  });
  expect(dmgRes.status()).toBe(201);
  const dmgBody = await dmgRes.json() as { id: string };

  const approveRes = await request.post(`/api/stock/damage-requests/${dmgBody.id}/decision`, {
    headers: smHeaders,
    data: { decision: 'approve' },
  });
  expect(approveRes.status()).toBe(200);
}

test('E2E-05-07 low stock alert raised once @P05', async ({ page, request }) => {
  // E2E-05-07
  const seeded = await seed(request, 'stock-paper-1200');
  const paperId = String(seeded.paperId);

  await createAndApproveDamageViaApi(request, paperId, 1000, 'Drop to reorder level');
  await createAndApproveDamageViaApi(request, paperId, 10, 'Still low');

  await loginAs(page, 'sm');
  await page.getByTestId('notifications-button').click();
  const list = page.getByTestId('notifications-list');
  await expect(list).toBeVisible();
  await expect(list.getByText('Low stock PAPER-A4-80', { exact: true })).toHaveCount(1);
  await expectNoHorizontalScroll(page);
});

test('E2E-05-08 out of stock alert @P05', async ({ page, request }) => {
  // E2E-05-08
  const seeded = await seed(request, 'stock-paper-1200');
  const paperId = String(seeded.paperId);

  await createAndApproveDamageViaApi(request, paperId, 1000, 'Drop to low');
  await createAndApproveDamageViaApi(request, paperId, 200, 'Drop to out');

  await loginAs(page, 'sm');
  await page.getByTestId('notifications-button').click();
  const list = page.getByTestId('notifications-list');
  await expect(list).toBeVisible();
  await expect(list.getByText('Out of stock PAPER-A4-80', { exact: true })).toHaveCount(1);

  await page.keyboard.press('Escape');
  await openStockPage(page);
  const row = balanceItems(page).filter({ hasText: 'PAPER-A4-80' }).filter({ hasText: 'STORE_2F' }).first();
  await expect(row.getByTestId('stock-state-tag')).toContainText('Out');
  await expectNoHorizontalScroll(page);
});

test('E2E-05-09 stock count shows variance @P05', async ({ page, request }) => {
  // E2E-05-09
  await seed(request, 'stock-paper-1200');

  await loginAs(page, 'sm');
  await openStockPage(page);

  await page.getByTestId('stock-tab-count').click();
  const countSection = page.getByTestId('stock-count');
  await expect(countSection).toBeVisible();

  await selectOption(page, 'stock-count-location', /STORE_2F/i);
  const lineInput = countSection.getByTestId('stock-count-input-PAPER-A4-80');
  await lineInput.fill('1190');
  await countSection.getByTestId('stock-count-submit').click();

  const report = countSection.getByTestId('stock-count-variance-report');
  await expect(report).toBeVisible();
  await expect(report).toContainText('PAPER-A4-80');
  await expect(report).toContainText('-10');

  await page.getByTestId('stock-tab-balances').click();
  const row = balanceItems(page).filter({ hasText: 'PAPER-A4-80' }).filter({ hasText: 'STORE_2F' }).first();
  await expect(row).toContainText('1190');
  await expectNoHorizontalScroll(page);
});

test('E2E-05-10 print lead cannot stock in to 6th floor store @P05 @api', async ({ request }) => {
  // E2E-05-10
  const seeded = await seed(request, 'items-basic');
  const paperId = String(seeded.paperId);
  const leadHeaders = await apiAs(request, 'printlead');

  const response = await request.post('/api/stock/in', {
    headers: leadHeaders,
    data: {
      itemId: paperId,
      locationCode: 'STORE_6F',
      quantity: 10,
      reference: 'FORBIDDEN-TEST',
    },
  });
  await expectProblem(response, 403, 'AUTH_FORBIDDEN');
});

test('E2E-05-11 stock screens usable on small phones @P05 @floor', async ({ page, request }) => {
  // E2E-05-11
  await seed(request, 'items-basic');
  await loginAs(page, 'printlead');
  await openStockPage(page);
  await expectNoHorizontalScroll(page);

  const viewportWidth = page.viewportSize()!.width;
  const isMobile = viewportWidth < 768;

  await page.getByTestId('stock-in').click();
  const stockInDrawer = page.getByTestId('stock-in-drawer');
  await expect(stockInDrawer).toBeVisible();
  if (isMobile) {
    const box = await page.locator('.ant-drawer-content-wrapper').filter({ has: stockInDrawer }).boundingBox();
    expect(box).not.toBeNull();
    expect(box!.width).toBeGreaterThanOrEqual(viewportWidth - 2);
  }
  await expect(stockInDrawer.getByTestId('stock-in-quantity')).toHaveAttribute('inputmode', 'numeric');
  await expectTouchTarget(stockInDrawer.getByTestId('stock-in-submit'));
  const submitBox1 = await stockInDrawer.getByTestId('stock-in-submit').boundingBox();
  expect(submitBox1?.height).toBeGreaterThanOrEqual(44);
  await expectNoHorizontalScroll(page);
  await page.keyboard.press('Escape');

  await page.getByTestId('damage-request').click();
  const damageDrawer = page.getByTestId('damage-request-drawer');
  await expect(damageDrawer).toBeVisible();
  if (isMobile) {
    const box = await page.locator('.ant-drawer-content-wrapper').filter({ has: damageDrawer }).boundingBox();
    expect(box).not.toBeNull();
    expect(box!.width).toBeGreaterThanOrEqual(viewportWidth - 2);
  }
  await expect(damageDrawer.getByTestId('damage-quantity')).toHaveAttribute('inputmode', 'numeric');
  const photoInput = damageDrawer.getByTestId('damage-photo-input');
  await expect(photoInput).toHaveAttribute('accept', 'image/*');
  await expect(photoInput).toHaveAttribute('capture', 'environment');
  await expectTouchTarget(damageDrawer.getByTestId('damage-submit'));
  const submitBox2 = await damageDrawer.getByTestId('damage-submit').boundingBox();
  expect(submitBox2?.height).toBeGreaterThanOrEqual(44);
  await expectNoHorizontalScroll(page);
});
