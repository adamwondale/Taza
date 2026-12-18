import { expect, test } from '@playwright/test';
import type { APIRequestContext, Page } from '@playwright/test';
import { apiAs, loginAs, logout } from '../support/auth';
import { setClock } from '../support/clock';
import { expectNoHorizontalScroll, expectProblem, expectTouchTarget, openNav, resetDb, seed } from '../support/helpers';

function addDaysIso(days: number): string {
  return new Date(Date.now() + days * 86_400_000).toISOString().slice(0, 10);
}

async function openOrders(page: Page, role = 'fm') {
  await loginAs(page, role);
  await openNav(page);
  await page.getByTestId('nav-item-orders').click();
  await expect(page).toHaveURL(/\/orders$/);
}

async function selectOption(page: Page, testId: string, optionName: string, index = 0) {
  await page.getByTestId(testId).nth(index).click();
  await page.getByRole('option', { name: optionName, exact: true }).last().click();
}

async function createOrderViaApi(
  request: APIRequestContext,
  headers: Record<string, string>,
  payload: Record<string, unknown>,
): Promise<{ id: string; orderNo: string }> {
  const response = await request.post('/api/orders', { headers, data: payload });
  expect(response.status()).toBe(201);
  return await response.json() as { id: string; orderNo: string };
}

test.beforeEach(async ({ request }) => {
  await resetDb(request);
});

test('E2E-03-01 manager creates a printing order with quotation @P03', async ({ page, request }) => {
  // E2E-03-01
  await seed(request, 'client-basic');
  await openOrders(page, 'fm');

  await expectTouchTarget(page.getByTestId('orders-create'));
  await page.getByTestId('orders-create').click();
  await expect(page).toHaveURL(/\/orders\/create$/);

  await selectOption(page, 'order-form-client', 'Abebe Printing Buyer');
  await page.getByTestId('order-form-title').fill('Flyers');
  await page.getByTestId('order-form-deadline').fill(addDaysIso(7));
  await selectOption(page, 'order-form-payment-terms', 'On delivery');

  await selectOption(page, 'order-line-kind', 'Print', 0);
  await page.getByTestId('order-line-description').nth(0).fill('A4 flyer');
  await page.getByTestId('order-line-quantity').nth(0).fill('1000');
  await page.getByTestId('order-line-unit').nth(0).fill('sheet');
  await page.getByTestId('order-line-unit-price').nth(0).fill('12.50');

  await expect(page.getByTestId('order-category')).toContainText('Printing');
  await expectTouchTarget(page.getByTestId('order-save'));
  await page.getByTestId('order-save').click();

  await expect(page).toHaveURL(/\/orders\/[0-9a-f-]+$/);
  await expect(page.getByText(/TZ-\d{4}-\d{5}/)).toBeVisible();
  await expect(page.getByTestId('order-category')).toContainText('Printing');
  await expect(page.getByTestId('order-status-badge')).toContainText('Pending review');
  await expect(page.getByTestId('order-total')).toContainText('12,500.00');
  await expect(page.getByTestId('order-total')).toContainText('ETB');
  await expectNoHorizontalScroll(page);
});

test('E2E-03-02 garment line requires size breakdown summing to its quantity @P03', async ({ page, request }) => {
  // E2E-03-02
  await seed(request, 'client-basic');
  await openOrders(page, 'fm');
  await page.getByTestId('orders-create').click();
  await expect(page).toHaveURL(/\/orders\/create$/);

  await selectOption(page, 'order-form-client', 'Abebe Printing Buyer');
  await page.getByTestId('order-form-title').fill('Uniform T-Shirts');
  await page.getByTestId('order-form-deadline').fill(addDaysIso(7));

  await selectOption(page, 'order-line-kind', 'Garment', 0);
  await page.getByTestId('order-line-description').nth(0).fill('Polo shirt');
  await page.getByTestId('order-line-quantity').nth(0).fill('100');
  await page.getByTestId('order-line-unit').nth(0).fill('pcs');
  await page.getByTestId('order-line-unit-price').nth(0).fill('350');

  const sizesGrid = page.getByTestId('order-line-sizes').nth(0);
  await sizesGrid.getByTestId('order-size-S').fill('40');
  await sizesGrid.getByTestId('order-size-M').fill('40');
  await sizesGrid.getByTestId('order-size-L').fill('10');

  await page.getByTestId('order-save').click();
  await expect(page.locator('.ant-form-item-explain-error')).toBeVisible();
  await expect(page).toHaveURL(/\/orders\/create$/);

  await sizesGrid.getByTestId('order-size-L').fill('20');
  await page.getByTestId('order-save').click();

  await expect(page).toHaveURL(/\/orders\/[0-9a-f-]+$/);
  await expect(page.getByTestId('order-category')).toContainText('Garment');
  await expectNoHorizontalScroll(page);
});

test('E2E-03-03 order list filters by category and status @P03', async ({ page, request }, testInfo) => {
  // E2E-03-03
  const seeded = await seed(request, 'client-basic');
  const clientId = String(seeded.clientId);
  const headers = await apiAs(request, 'fm');
  const deadline = addDaysIso(7);

  await createOrderViaApi(request, headers, {
    clientId,
    title: 'Flyers Batch',
    specifications: { description: null },
    deadline,
    paymentTerms: 'onDelivery',
    lines: [{ kind: 'print', description: 'Flyer', quantity: 500, unit: 'sheet', unitPrice: 10 }],
  });
  await createOrderViaApi(request, headers, {
    clientId,
    title: 'Staff Polos',
    specifications: { description: null },
    deadline,
    paymentTerms: 'onDelivery',
    lines: [{
      kind: 'garment',
      description: 'Polo',
      quantity: 50,
      unit: 'pcs',
      unitPrice: 300,
      sizeBreakdown: { M: 25, L: 25 },
    }],
  });

  await openOrders(page, 'fm');
  await expect(page.getByText('Flyers Batch')).toBeVisible();
  await expect(page.getByText('Staff Polos')).toBeVisible();

  await selectOption(page, 'orders-filter-category', 'Garment');
  await expect(page.getByText('Staff Polos')).toBeVisible();
  await expect(page.getByText('Flyers Batch')).toHaveCount(0);

  if (testInfo.project.name === 'mobile' || testInfo.project.name === 'small') {
    await expect(page.getByTestId('order-card')).toHaveCount(1);
  } else {
    await expect(page.locator('tbody tr')).toHaveCount(1);
  }

  await selectOption(page, 'orders-filter-status', 'Cancelled');
  await expect(page.getByText('Staff Polos')).toHaveCount(0);
  await expectNoHorizontalScroll(page);
});

test('E2E-03-04 overdue orders are highlighted @P03', async ({ page, request }) => {
  // E2E-03-04
  await setClock(request, '2026-12-01');
  const seeded = await seed(request, 'client-basic');
  const headers = await apiAs(request, 'fm');
  await createOrderViaApi(request, headers, {
    clientId: String(seeded.clientId),
    title: 'Urgent Brochures',
    specifications: { description: null },
    deadline: '2026-12-02',
    paymentTerms: 'onDelivery',
    lines: [{ kind: 'print', description: 'Brochure', quantity: 200, unit: 'pcs', unitPrice: 25 }],
  });

  await setClock(request, '2026-12-04');
  await openOrders(page, 'fm');

  await expect(page.getByTestId('order-overdue-tag')).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('E2E-03-05 board view groups orders by status @P03', async ({ page, request }, testInfo) => {
  // E2E-03-05
  await seed(request, 'order-pending-printing');
  await openOrders(page, 'fm');

  await page.getByTestId('orders-view-toggle').getByText('Board').click();
  const board = page.getByTestId('orders-board');
  await expect(board).toBeVisible();

  if (testInfo.project.name === 'mobile' || testInfo.project.name === 'small') {
    await expect(board.locator('.ant-segmented')).toBeVisible();
    await expect(board.getByTestId('order-card')).toHaveCount(1);
  } else {
    const column = board.getByTestId('orders-board-column-pendingReview');
    await expect(column).toBeVisible();
    await expect(column).toContainText('Pending review');
    await expect(column.getByTestId('order-card')).toHaveCount(1);
  }

  await expectNoHorizontalScroll(page);
});

test('E2E-03-06 manager puts order on hold and resumes @P03', async ({ page, request }) => {
  // E2E-03-06
  const seeded = await seed(request, 'order-pending-printing');
  const orderId = String(seeded.orderId);

  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);
  await expect(page.getByTestId('order-status-badge')).toContainText('Pending review');

  await page.getByTestId('action-hold').click();
  await page.getByTestId('reason-input').fill('Client travelling');
  await page.getByTestId('reason-confirm').click();

  await expect(page.getByTestId('order-status-badge')).toContainText('On hold');

  await page.getByTestId('action-resume').click();
  await expect(page.getByTestId('order-status-badge')).toContainText('Pending review');

  const timeline = page.getByTestId('order-timeline');
  await expect(timeline).toContainText('Client travelling');
  await expect(timeline).toContainText('On hold');
  await expect(timeline).toContainText('Pending review');
  await expectNoHorizontalScroll(page);
});

test('E2E-03-07 hold without reason is blocked @P03', async ({ page, request }) => {
  // E2E-03-07
  const seeded = await seed(request, 'order-pending-printing');
  const orderId = String(seeded.orderId);

  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);
  await page.getByTestId('action-hold').click();
  await page.getByTestId('reason-confirm').click();

  await expect(page.locator('.ant-form-item-explain-error')).toBeVisible();
  await expect(page.getByTestId('order-status-badge')).toContainText('Pending review');
  await expectNoHorizontalScroll(page);
});

test('E2E-03-08 first manager has no cancel button; second manager cancels @P03', async ({ page, request }) => {
  // E2E-03-08
  const seeded = await seed(request, 'order-pending-printing');
  const orderId = String(seeded.orderId);

  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);
  await expect(page.getByTestId('action-hold')).toBeVisible();
  await expect(page.getByTestId('action-cancel')).toHaveCount(0);

  await logout(page);
  await loginAs(page, 'sm');
  await page.goto(`/orders/${orderId}`);
  await page.getByTestId('action-cancel').click();
  await page.getByTestId('reason-input').fill('Client cancelled order');
  await page.getByTestId('reason-confirm').click();

  await expect(page.getByTestId('order-status-badge')).toContainText('Cancelled');
  await expect(page.getByTestId('action-hold')).toHaveCount(0);
  await expect(page.getByTestId('action-resume')).toHaveCount(0);
  await expect(page.getByTestId('action-cancel')).toHaveCount(0);
  await expectNoHorizontalScroll(page);
});

test('E2E-03-09 api rejects resume on non-held order @P03 @api', async ({ request }) => {
  // E2E-03-09
  const seeded = await seed(request, 'order-pending-printing');
  const orderId = String(seeded.orderId);
  const headers = await apiAs(request, 'fm');

  const response = await request.post(`/api/orders/${orderId}/actions/resume`, {
    headers,
    data: {},
  });
  await expectProblem(response, 409, 'ORDER_INVALID_TRANSITION');
});

test('E2E-03-10 designer sees order without prices @P03', async ({ page, request }) => {
  // E2E-03-10
  const seeded = await seed(request, 'order-pending-printing');
  const orderId = String(seeded.orderId);
  const headers = await apiAs(request, 'designer1');

  const apiResponse = await request.get(`/api/orders/${orderId}`, { headers });
  expect(apiResponse.status()).toBe(200);
  const body = await apiResponse.json() as Record<string, unknown>;
  expect(body).not.toHaveProperty('totalAmount');
  expect(body).not.toHaveProperty('subtotal');
  expect(body).not.toHaveProperty('discount');
  const lines = body.lines as Record<string, unknown>[];
  expect(lines.length).toBeGreaterThan(0);
  for (const line of lines) {
    expect(line).not.toHaveProperty('unitPrice');
    expect(line).not.toHaveProperty('lineTotal');
  }

  await loginAs(page, 'designer1');
  await page.goto(`/orders/${orderId}`);
  await expect(page.getByTestId('order-status-badge')).toContainText('Pending review');
  await expect(page.getByTestId('order-total')).toHaveCount(0);
  await expect(page.getByText('12,500')).toHaveCount(0);
  await expectNoHorizontalScroll(page);
});

test('E2E-03-11 re-order duplicates specifications @P03', async ({ page, request }) => {
  // E2E-03-11
  const seeded = await seed(request, 'order-pending-printing');
  const orderId = String(seeded.orderId);
  const originalNo = String(seeded.orderNo);

  await loginAs(page, 'fm');
  await page.goto(`/orders/${orderId}`);
  await expect(page.getByText(originalNo)).toBeVisible();

  await page.getByTestId('order-duplicate').click();
  await expect(page).toHaveURL(new RegExp(`/orders/(?!${orderId}$)[0-9a-f-]+$`));
  await expect(page.getByText(/TZ-\d{4}-\d{5}/)).toBeVisible();
  await expect(page.getByText(originalNo)).toHaveCount(0);
  await expect(page.getByRole('heading', { name: /A4 Flyers/ })).toBeVisible();
  await expect(page.getByText(/^(\d+\.\s*)?A4 flyer$/)).toBeVisible();
  await expect(page.getByTestId('order-status-badge')).toContainText('Pending review');
  await expectNoHorizontalScroll(page);
});

test('E2E-03-12 order form is single column and save bar sticky on small screens @P03 @floor', async ({ page }, testInfo) => {
  // E2E-03-12
  await loginAs(page, 'fm');
  await page.goto('/orders/create');
  await expect(page.getByTestId('order-form-title')).toBeVisible();

  if (testInfo.project.name === 'small' || testInfo.project.name === 'mobile') {
    const bar = page.getByTestId('mobile-action-bar');
    await expect(bar).toBeVisible();
    const save = bar.getByTestId('order-save');
    await expect(save).toBeVisible();
    await expectTouchTarget(save);

    const titleBox = await page.getByTestId('order-form-title').boundingBox();
    const deadlineBox = await page.getByTestId('order-form-deadline').boundingBox();
    expect(titleBox).not.toBeNull();
    expect(deadlineBox).not.toBeNull();
    expect(deadlineBox!.y).toBeGreaterThan(titleBox!.y);
  } else {
    await expect(page.getByTestId('order-save')).toBeVisible();
  }

  await expectNoHorizontalScroll(page);
});

test('E2E-03-13 mixed order with print, garment and service lines @P03', async ({ page, request }) => {
  // E2E-03-13
  await seed(request, 'client-basic');
  await openOrders(page, 'fm');
  await page.getByTestId('orders-create').click();
  await expect(page).toHaveURL(/\/orders\/create$/);

  await selectOption(page, 'order-form-client', 'Abebe Printing Buyer');
  await page.getByTestId('order-form-title').fill('Event Package');
  await page.getByTestId('order-form-deadline').fill(addDaysIso(10));

  await selectOption(page, 'order-line-kind', 'Print', 0);
  await page.getByTestId('order-line-description').nth(0).fill('Banner');
  await page.getByTestId('order-line-quantity').nth(0).fill('2');
  await page.getByTestId('order-line-unit').nth(0).fill('pcs');
  await page.getByTestId('order-line-unit-price').nth(0).fill('1500');

  await page.getByTestId('order-line-add').click();
  await selectOption(page, 'order-line-kind', 'Garment', 1);
  await page.getByTestId('order-line-description').nth(1).fill('T-shirt');
  await page.getByTestId('order-line-quantity').nth(1).fill('100');
  await page.getByTestId('order-line-unit').nth(1).fill('pcs');
  await page.getByTestId('order-line-unit-price').nth(1).fill('350');
  const sizesGrid = page.getByTestId('order-line-sizes').nth(0);
  await sizesGrid.getByTestId('order-size-S').fill('50');
  await sizesGrid.getByTestId('order-size-M').fill('50');

  await page.getByTestId('order-line-add').click();
  await selectOption(page, 'order-line-kind', 'Service', 2);
  await page.getByTestId('order-line-description').nth(2).fill('Design fee');
  await page.getByTestId('order-line-quantity').nth(2).fill('1');
  await page.getByTestId('order-line-unit').nth(2).fill('job');
  await page.getByTestId('order-line-unit-price').nth(2).fill('2000');

  await expect(page.getByTestId('order-category')).toContainText('Mixed');
  await page.getByTestId('order-save').click();

  await expect(page).toHaveURL(/\/orders\/[0-9a-f-]+$/);
  await expect(page.getByTestId('order-category')).toContainText('Mixed');
  await expect(page.getByText('Banner')).toBeVisible();
  await expect(page.getByText('T-shirt')).toBeVisible();
  await expect(page.getByText('Design fee')).toBeVisible();
  await expect(page.getByTestId('order-total')).toContainText('40,000.00');
  await expect(page.getByTestId('order-total')).toContainText('ETB');

  await openNav(page);
  await page.getByTestId('nav-item-orders').click();
  await selectOption(page, 'orders-filter-category', 'Mixed');
  await expect(page.getByText('Event Package')).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('E2E-03-14 order lines editor works on small phones @P03 @floor', async ({ page }) => {
  // E2E-03-14
  await loginAs(page, 'fm');
  await page.goto('/orders/create');

  await page.getByTestId('order-line-add').click();
  const cards = page.getByTestId('order-line-card');
  await expect(cards).toHaveCount(2);
  const card0Box = await cards.nth(0).boundingBox();
  const card1Box = await cards.nth(1).boundingBox();
  expect(card0Box).not.toBeNull();
  expect(card1Box).not.toBeNull();
  expect(card1Box!.y).toBeGreaterThan(card0Box!.y);

  await selectOption(page, 'order-line-kind', 'Garment', 1);
  const sizesGrid = page.getByTestId('order-line-sizes').nth(0);
  await expect(sizesGrid).toBeVisible();
  await sizesGrid.getByTestId('order-size-S').fill('10');
  await sizesGrid.getByTestId('order-size-M').fill('15');
  await sizesGrid.getByTestId('order-size-L').fill('20');
  await sizesGrid.getByTestId('order-size-XL').fill('5');

  const boxS = await sizesGrid.getByTestId('order-size-S').boundingBox();
  const boxXL = await sizesGrid.getByTestId('order-size-XL').boundingBox();
  expect(boxS).not.toBeNull();
  expect(boxXL).not.toBeNull();
  expect(boxXL!.x + boxXL!.width).toBeLessThanOrEqual(page.viewportSize()!.width);

  await expectNoHorizontalScroll(page);
});
