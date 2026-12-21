import { expect, test } from '@playwright/test';
import type { APIRequestContext, Locator, Page } from '@playwright/test';
import { apiAs, loginAs, logout } from '../support/auth';
import { expectNoHorizontalScroll, openNav, resetDb, seed } from '../support/helpers';

function balanceItems(page: Page): Locator {
  return page.getByTestId('stock-balance-row').or(page.getByTestId('stock-balance-card'));
}

async function openStockPage(page: Page) {
  await openNav(page);
  await page.getByTestId('nav-item-stock').click();
  await expect(page).toHaveURL(/\/stock$/);
}

async function openOrderMaterialsTab(page: Page, orderId: string) {
  await page.goto(`/orders/${orderId}`);
  await page.getByTestId('tab-materials').click();
  await expect(page.getByTestId('material-status')).toBeVisible();
}

async function selectDropdownOption(page: Page, trigger: Locator, optionText: string | RegExp) {
  await trigger.click();
  const dropdown = page.locator('.ant-select-dropdown:not(.ant-select-dropdown-hidden)');
  await expect(dropdown).toHaveCount(1);
  const option = dropdown.locator('.ant-select-item-option').filter({ hasText: optionText }).first();
  await expect(option).toBeVisible();
  await option.click();
  await expect(dropdown).toHaveCount(0);
}

async function stockInViaApi(
  request: APIRequestContext,
  role: 'sm' | 'printlead' | 'garmentlead',
  itemId: string,
  locationCode: string,
  quantity: number,
  reference: string,
) {
  const headers = await apiAs(request, role);
  const res = await request.post('/api/stock/in', {
    headers,
    data: { itemId, locationCode, quantity, reference },
  });
  expect(res.status()).toBe(201);
}

async function createOrderViaApi(
  request: APIRequestContext,
  clientId: string,
  title: string,
  kind: 'printing' | 'garment',
): Promise<string> {
  const fmHeaders = await apiAs(request, 'fm');
  const deadline = new Date(Date.now() + 7 * 86_400_000).toISOString().slice(0, 10);
  const res = await request.post('/api/orders', {
    headers: fmHeaders,
    data: {
      clientId,
      title,
      specifications: { description: `${title} description` },
      deadline,
      priority: 'normal',
      sampleRequired: false,
      paymentTerms: 'onDelivery',
      depositPercent: 0,
      depositGate: 'beforeProduction',
      discount: 0,
      lines: [
        kind === 'printing'
          ? {
              kind: 'print',
              description: title,
              quantity: 100,
              unit: 'pcs',
              unitPrice: 10,
            }
          : {
              kind: 'garment',
              description: title,
              quantity: 50,
              unit: 'pcs',
              unitPrice: 200,
              sizeBreakdown: { M: 50 },
            },
      ],
    },
  });
  expect(res.status()).toBe(201);
  const body = (await res.json()) as { id: string };
  return body.id;
}

async function definePaperMaterialViaApi(
  request: APIRequestContext,
  orderId: string,
  paperId: string,
  quantity: number,
) {
  const smHeaders = await apiAs(request, 'sm');
  const res = await request.put(`/api/orders/${orderId}/materials`, {
    headers: smHeaders,
    data: {
      lines: [
        {
          itemId: paperId,
          description: 'A4 Paper 80gsm',
          quantity,
          unit: 'sheet',
          source: 'taza',
          stage: 'production',
        },
      ],
    },
  });
  expect(res.status()).toBe(200);
  return (await res.json()) as {
    materialStatus: string;
    lines: Array<{ id: string; quantity: number; reservedQty: number }>;
  };
}

test.beforeEach(async ({ request }) => {
  await resetDb(request);
});

test('E2E-06-01 AT-01 enough stock is reserved @P06', async ({ page, request }) => {
  // E2E-06-01
  await seed(request, 'stock-paper-1200');
  const orderSeed = await seed(request, 'order-pending-printing');
  const orderId = String(orderSeed.orderId);

  await loginAs(page, 'sm');
  await openOrderMaterialsTab(page, orderId);

  await page.getByTestId('material-add').click();
  const line = page.getByTestId('material-line').first();
  await expect(line).toBeVisible();

  await selectDropdownOption(page, line.locator('.ant-select.ant-select-show-search').first(), /PAPER-A4-80/i);
  const qtyInput = line.locator('input[inputmode="decimal"]');
  await qtyInput.fill('1000');

  await page.getByTestId('material-save').click();

  await expect(page.getByTestId('material-status')).toContainText(/Ready/i);
  await expect(page.getByTestId('material-reserved-0')).toContainText('1000/1000');
  await expectNoHorizontalScroll(page);

  await openStockPage(page);
  const row = balanceItems(page).filter({ hasText: 'PAPER-A4-80' }).filter({ hasText: 'STORE_2F' }).first();
  await expect(row).toContainText('200');
  await expect(row).toContainText('1000');
  await expectNoHorizontalScroll(page);
});

test('E2E-06-02 AT-02 shortage reserves partially and alerts @P06', async ({ page, request }) => {
  // E2E-06-02
  const itemsSeed = await seed(request, 'items-basic');
  const paperId = String(itemsSeed.paperId);
  await stockInViaApi(request, 'printlead', paperId, 'STORE_2F', 500, 'SHORTAGE-INIT');
  const orderSeed = await seed(request, 'order-pending-printing');
  const orderId = String(orderSeed.orderId);

  await loginAs(page, 'sm');
  await openOrderMaterialsTab(page, orderId);

  await page.getByTestId('material-add').click();
  const line = page.getByTestId('material-line').first();
  await selectDropdownOption(page, line.locator('.ant-select.ant-select-show-search').first(), /PAPER-A4-80/i);
  await line.locator('input[inputmode="decimal"]').fill('1000');
  await page.getByTestId('material-save').click();

  await expect(page.getByTestId('material-status')).toContainText(/Shortage/i);
  await expect(page.getByTestId('material-reserved-0')).toContainText('500/1000');

  await page.getByTestId('notifications-button').click();
  const smList = page.getByTestId('notifications-list');
  await expect(smList).toBeVisible();
  await expect(smList).toContainText(/Shortage/i);
  await expect(smList).toContainText('500');
  await expectNoHorizontalScroll(page);

  await page.keyboard.press('Escape');
  await logout(page);
  await loginAs(page, 'fm');
  await page.getByTestId('notifications-button').click();
  const fmList = page.getByTestId('notifications-list');
  await expect(fmList).toBeVisible();
  await expect(fmList).toContainText(/Shortage/i);
  await expect(fmList).toContainText('500');
  await expectNoHorizontalScroll(page);
});

test('E2E-06-03 stock in completes the shortage @P06', async ({ page, request }) => {
  // E2E-06-03
  const itemsSeed = await seed(request, 'items-basic');
  const paperId = String(itemsSeed.paperId);
  await stockInViaApi(request, 'printlead', paperId, 'STORE_2F', 500, 'SHORTAGE-INIT');
  const orderSeed = await seed(request, 'order-pending-printing');
  const orderId = String(orderSeed.orderId);

  const initial = await definePaperMaterialViaApi(request, orderId, paperId, 1000);
  expect(initial.materialStatus).toMatch(/Shortage/i);

  await stockInViaApi(request, 'printlead', paperId, 'STORE_2F', 600, 'SHORTAGE-FILL');

  await loginAs(page, 'sm');
  await openOrderMaterialsTab(page, orderId);

  await expect(page.getByTestId('material-status')).toContainText(/Ready/i);
  await expect(page.getByTestId('material-reserved-0')).toContainText('1000/1000');
  await expectNoHorizontalScroll(page);
});

test('E2E-06-04 client material order waits for receipt @P06', async ({ page, request }) => {
  // E2E-06-04
  await seed(request, 'items-basic');
  const orderSeed = await seed(request, 'order-pending-garment');
  const orderId = String(orderSeed.orderId);

  const smHeaders = await apiAs(request, 'sm');
  const balancesBeforeRes = await request.get('/api/stock', { headers: smHeaders });
  expect(balancesBeforeRes.status()).toBe(200);
  const balancesBefore = await balancesBeforeRes.json();

  await loginAs(page, 'sm');
  await openOrderMaterialsTab(page, orderId);

  await page.getByTestId('material-add').click();
  const line = page.getByTestId('material-line').first();
  await selectDropdownOption(page, line.locator('.ant-select').first(), /Client/i);

  await line.locator('input[type="text"], input:not([readonly]):not([role="combobox"]):not([inputmode="decimal"])').first().fill('Client fabric');
  await line.locator('input[inputmode="decimal"]').fill('50');
  await line.locator('input[type="text"], input:not([readonly]):not([role="combobox"]):not([inputmode="decimal"])').last().fill('m');

  await page.getByTestId('material-save').click();
  await expect(page.getByTestId('material-status')).toContainText(/Awaiting client material/i);
  await expect(page.getByTestId('material-reserved-0')).toContainText('0/50');

  await page.getByTestId('client-receipt').first().click();
  await expect(page.getByTestId('client-receipt-qty')).toBeVisible();
  await page.getByTestId('client-receipt-qty').fill('50');
  await page.getByTestId('client-receipt-note').fill('Good condition');
  await page.getByTestId('client-receipt-submit').click();

  await expect(page.getByTestId('material-status')).toContainText(/External/i);
  await expect(page.getByTestId('material-reserved-0')).toContainText('50/50');
  await expectNoHorizontalScroll(page);

  const balancesAfterRes = await request.get('/api/stock', { headers: smHeaders });
  expect(balancesAfterRes.status()).toBe(200);
  const balancesAfter = await balancesAfterRes.json();
  expect(balancesAfter).toEqual(balancesBefore);
});

test('E2E-06-05 reducing quantity releases stock @P06', async ({ page, request }) => {
  // E2E-06-05
  const stockSeed = await seed(request, 'stock-paper-1200');
  const paperId = String(stockSeed.paperId);
  const orderSeed = await seed(request, 'order-pending-printing');
  const orderId = String(orderSeed.orderId);

  await definePaperMaterialViaApi(request, orderId, paperId, 1000);

  await loginAs(page, 'sm');
  await openOrderMaterialsTab(page, orderId);

  const line = page.getByTestId('material-line').first();
  await line.locator('input[inputmode="decimal"]').fill('600');
  await page.getByTestId('material-save').click();

  await expect(page.getByTestId('material-status')).toContainText(/Ready/i);
  await expect(page.getByTestId('material-reserved-0')).toContainText('600/600');

  await openStockPage(page);
  const row = balanceItems(page).filter({ hasText: 'PAPER-A4-80' }).filter({ hasText: 'STORE_2F' }).first();
  await expect(row).toContainText('600');
  await expectNoHorizontalScroll(page);
});

test('E2E-06-06 cancel releases reservations @P06', async ({ page, request }) => {
  // E2E-06-06
  const stockSeed = await seed(request, 'stock-paper-1200');
  const paperId = String(stockSeed.paperId);
  const orderSeed = await seed(request, 'order-pending-printing');
  const orderId = String(orderSeed.orderId);

  await definePaperMaterialViaApi(request, orderId, paperId, 1000);

  await loginAs(page, 'sm');
  await page.goto(`/orders/${orderId}`);
  await page.getByTestId('action-cancel').click();
  await page.getByTestId('reason-input').fill('Client cancelled job');
  await page.getByTestId('reason-confirm').click();
  await expect(page.getByTestId('order-status-badge')).toContainText(/Cancelled/i);

  const smHeaders = await apiAs(request, 'sm');
  const balancesRes = await request.get('/api/stock?location=STORE_2F', { headers: smHeaders });
  expect(balancesRes.status()).toBe(200);
  const balances = (await balancesRes.json()) as Array<{ itemId: string; available: number; reserved: number }>;
  const paper = balances.find((b) => b.itemId === paperId);
  expect(paper?.available).toBe(1200);
  expect(paper?.reserved).toBe(0);

  await openStockPage(page);
  const row = balanceItems(page).filter({ hasText: 'PAPER-A4-80' }).filter({ hasText: 'STORE_2F' }).first();
  await expect(row).toContainText('1200');
  await expectNoHorizontalScroll(page);
});

test('E2E-06-07 first manager sees materials read-only @P06', async ({ page, request }) => {
  // E2E-06-07
  const stockSeed = await seed(request, 'stock-paper-1200');
  const paperId = String(stockSeed.paperId);
  const orderSeed = await seed(request, 'order-pending-printing');
  const orderId = String(orderSeed.orderId);

  await definePaperMaterialViaApi(request, orderId, paperId, 200);

  await loginAs(page, 'fm');
  await openOrderMaterialsTab(page, orderId);

  await expect(page.getByTestId('material-line')).toHaveCount(1);
  await expect(page.getByTestId('material-add')).toHaveCount(0);
  await expect(page.getByTestId('material-save')).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  const fmHeaders = await apiAs(request, 'fm');
  const putRes = await request.put(`/api/orders/${orderId}/materials`, {
    headers: fmHeaders,
    data: {
      lines: [
        {
          itemId: paperId,
          description: 'Attempt by FM',
          quantity: 100,
          unit: 'sheet',
          source: 'taza',
          stage: 'production',
        },
      ],
    },
  });
  expect(putRes.status()).toBe(403);
});

test('E2E-06-08 concurrent reservations never oversell @P06 @api', async ({ request }) => {
  // E2E-06-08
  const itemsSeed = await seed(request, 'items-basic');
  const paperId = String(itemsSeed.paperId);
  await stockInViaApi(request, 'printlead', paperId, 'STORE_2F', 1000, 'CONCURRENT-INIT');

  const order1Seed = await seed(request, 'order-pending-printing');
  const clientId = String(order1Seed.clientId);
  const order1Id = String(order1Seed.orderId);
  const order2Id = await createOrderViaApi(request, clientId, 'Concurrent Flyers B', 'printing');

  const smHeaders = await apiAs(request, 'sm');
  const payload = {
    lines: [
      {
        itemId: paperId,
        description: 'A4 Paper 80gsm',
        quantity: 900,
        unit: 'sheet',
        source: 'taza',
        stage: 'production',
      },
    ],
  };

  const [res1, res2] = await Promise.all([
    request.put(`/api/orders/${order1Id}/materials`, { headers: smHeaders, data: payload }),
    request.put(`/api/orders/${order2Id}/materials`, { headers: smHeaders, data: payload }),
  ]);

  expect(res1.status()).toBe(200);
  expect(res2.status()).toBe(200);

  const body1 = (await res1.json()) as { materialStatus: string; lines: Array<{ reservedQty: number }> };
  const body2 = (await res2.json()) as { materialStatus: string; lines: Array<{ reservedQty: number }> };

  const statuses = [body1.materialStatus, body2.materialStatus].sort();
  expect(statuses).toEqual(['Ready', 'Shortage']);

  const totalReserved = (body1.lines[0]?.reservedQty ?? 0) + (body2.lines[0]?.reservedQty ?? 0);
  expect(totalReserved).toBeLessThanOrEqual(1000);
  expect(totalReserved).toBe(1000);

  const balancesRes = await request.get('/api/stock?location=STORE_2F', { headers: smHeaders });
  expect(balancesRes.status()).toBe(200);
  const balances = (await balancesRes.json()) as Array<{ itemId: string; onHand: number; reserved: number }>;
  const paper = balances.find((b) => b.itemId === paperId);
  expect(paper?.onHand).toBe(1000);
  expect(paper?.reserved).toBe(1000);
});

test('E2E-06-09 materials tab readable on phones @P06', async ({ page, request }) => {
  // E2E-06-09
  const stockSeed = await seed(request, 'stock-paper-1200');
  const paperId = String(stockSeed.paperId);
  const orderSeed = await seed(request, 'order-pending-printing');
  const orderId = String(orderSeed.orderId);

  await definePaperMaterialViaApi(request, orderId, paperId, 300);

  await loginAs(page, 'sm');
  await openOrderMaterialsTab(page, orderId);

  const line = page.getByTestId('material-line').first();
  await expect(line).toBeVisible();
  if (page.viewportSize()!.width < 768) {
    await expect(line).toHaveClass(/ant-card/);
  }
  await expect(page.getByTestId('material-reserved-0').locator('.ant-progress')).toBeVisible();
  await expectNoHorizontalScroll(page);
});
