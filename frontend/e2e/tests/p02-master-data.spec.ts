import { expect, test } from '@playwright/test';
import type { Page } from '@playwright/test';
import { apiAs, loginAs } from '../support/auth';
import { expectNoHorizontalScroll, expectProblem, expectTouchTarget, openNav, resetDb, seed } from '../support/helpers';

test.beforeEach(async ({ request }) => {
  await resetDb(request);
});

test('E2E-02-01 manager creates a client @P02', async ({ page }) => {
  // E2E-02-01
  await openClients(page);
  await expectTouchTarget(page.getByTestId('clients-create'));
  await page.getByTestId('clients-create').click();
  await page.getByTestId('clients-form-name').fill('Selam Garments PLC');
  await page.getByTestId('clients-form-type').click();
  await page.getByRole('option', { name: 'Company', exact: true }).click();
  await page.getByTestId('clients-form-phone').fill('0911222333');
  await expectTouchTarget(page.getByTestId('clients-form-save'));
  await page.getByTestId('clients-form-save').click();

  await expect(page).toHaveURL(/\/clients\/[0-9a-f-]+$/);
  await expect(page.getByRole('heading', { name: 'Selam Garments PLC' })).toBeVisible();
  await expectNoHorizontalScroll(page);

  await openNav(page);
  await page.getByTestId('nav-item-clients').click();
  await expect(page).toHaveURL(/\/clients$/);
  await expect(page.getByText('Selam Garments PLC')).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('E2E-02-02 duplicate phone shows warning but allows save @P02', async ({ page, request }) => {
  // E2E-02-02
  await seed(request, 'client-basic');
  await openClients(page);
  await page.getByTestId('clients-create').click();
  await page.getByTestId('clients-form-name').fill('Abebe Branch Office');
  await page.getByTestId('clients-form-type').click();
  await page.getByRole('option', { name: 'Company', exact: true }).click();
  await page.getByTestId('clients-form-phone').fill('+251911000001');
  await page.getByTestId('clients-form-save').click();

  const warning = page.getByTestId('client-duplicate-warning');
  await expect(warning).toBeVisible();
  await expect(warning).toContainText('Abebe Printing Buyer');
  await expectTouchTarget(page.getByTestId('client-save-anyway'));
  await page.getByTestId('client-save-anyway').click();

  await expect(page).toHaveURL(/\/clients\/[0-9a-f-]+$/);
  await expect(page.getByRole('heading', { name: 'Abebe Branch Office' })).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('E2E-02-03 invalid phone blocks save with field error @P02', async ({ page }) => {
  // E2E-02-03
  let createdSucceeded = false;
  page.on('response', (response) => {
    if (response.url().endsWith('/api/clients') && response.request().method() === 'POST' && response.ok()) {
      createdSucceeded = true;
    }
  });

  await openClients(page);
  await page.getByTestId('clients-create').click();
  await page.getByTestId('clients-form-name').fill('Invalid Phone Client');
  await page.getByTestId('clients-form-type').click();
  await page.getByRole('option', { name: 'Company', exact: true }).click();
  await page.getByTestId('clients-form-phone').fill('12345');
  await page.getByTestId('clients-form-save').click();

  const phoneField = page.locator('.ant-form-item').filter({ has: page.getByTestId('clients-form-phone') });
  await expect(phoneField.locator('.ant-form-item-explain-error')).toBeVisible();
  expect(createdSucceeded).toBe(false);
  await expect(page).toHaveURL(/\/clients$/);
  await expectNoHorizontalScroll(page);
});

test('E2E-02-04 client search finds by phone @P02', async ({ page, request }, testInfo) => {
  // E2E-02-04
  await seed(request, 'client-basic');
  const headers = await apiAs(request, 'fm');
  const createOther = await request.post('/api/clients', {
    headers,
    data: { name: 'Dawit Trading', type: 'company', phones: ['0911999888'] },
  });
  expect(createOther.status()).toBe(201);

  await openClients(page);
  await expect(page.getByText('Dawit Trading')).toBeVisible();
  await page.getByTestId('clients-search').fill('0911000001');

  await expect(page.getByText('Abebe Printing Buyer')).toBeVisible();
  await expect(page.getByText('Dawit Trading')).toHaveCount(0);
  if (testInfo.project.name === 'mobile' || testInfo.project.name === 'small') {
    await expect(page.getByTestId('client-card')).toHaveCount(1);
  } else {
    await expect(page.locator('tbody tr')).toHaveCount(1);
  }
  await expectNoHorizontalScroll(page);
});

test('E2E-02-05 designer cannot create clients @P02 @api', async ({ request }) => {
  // E2E-02-05
  const headers = await apiAs(request, 'designer1');
  const response = await request.post('/api/clients', {
    headers,
    data: {
      name: 'Blocked Client',
      type: 'company',
      phones: ['0911222333'],
    },
  });
  await expectProblem(response, 403, 'AUTH_FORBIDDEN');
});

test('E2E-02-06 second manager creates item with store reorder level @P02', async ({ page }) => {
  // E2E-02-06
  await openItems(page);
  await expectTouchTarget(page.getByTestId('items-create'));
  await page.getByTestId('items-create').click();
  await page.getByTestId('items-form-code').fill('PAPER-A3');
  await page.getByTestId('items-form-name-en').fill('A3 Paper');
  await page.getByTestId('items-form-name-am').fill('ወረቀት A3');
  await page.getByTestId('items-form-category').click();
  await page.getByRole('option', { name: 'Paper', exact: true }).click();
  await page.getByTestId('items-form-unit').fill('sheet');
  await page.getByTestId('item-reorder-STORE_2F').fill('100');
  await expectTouchTarget(page.getByTestId('items-form-save'));
  await page.getByTestId('items-form-save').click();

  await expect(page).toHaveURL(/\/items\/[0-9a-f-]+$/);
  await expect(page.getByText('PAPER-A3')).toBeVisible();
  const storeRow = page.locator('[data-testid="item-location-STORE_2F"]');
  await expect(storeRow).toContainText('STORE_2F');
  await expect(storeRow).toContainText('100');
  await expectNoHorizontalScroll(page);
});

test('E2E-02-07 item list shows cards on small screens @P02', async ({ page, request }, testInfo) => {
  // E2E-02-07
  await seed(request, 'items-basic');
  await openItems(page);

  if (testInfo.project.name === 'mobile' || testInfo.project.name === 'small') {
    await expect(page.getByTestId('item-card')).toHaveCount(2);
    await expect(page.getByRole('table')).toHaveCount(0);
  } else {
    await expect(page.getByRole('table')).toBeVisible();
    await expect(page.getByText('PAPER-A4-80')).toBeVisible();
    await expect(page.getByText('FABRIC-COTTON')).toBeVisible();
  }
  await expectNoHorizontalScroll(page);
});

test('E2E-02-08 duplicate item code rejected @P02', async ({ page, request }) => {
  // E2E-02-08
  await seed(request, 'items-basic');
  await openItems(page);
  await page.getByTestId('items-create').click();
  await page.getByTestId('items-form-code').fill('PAPER-A4-80');
  await page.getByTestId('items-form-name-en').fill('Duplicate Paper');
  await page.getByTestId('items-form-name-am').fill('ድጋሚ ወረቀት');
  await page.getByTestId('items-form-category').click();
  await page.getByRole('option', { name: 'Paper', exact: true }).click();
  await page.getByTestId('items-form-unit').fill('sheet');
  await page.getByTestId('items-form-save').click();

  const codeField = page.locator('.ant-form-item').filter({ has: page.getByTestId('items-form-code') });
  await expect(codeField.locator('.ant-form-item-explain-error')).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('E2E-02-09 supplier created and listed @P02', async ({ page }) => {
  // E2E-02-09
  await openSuppliers(page);
  await expectTouchTarget(page.getByTestId('suppliers-create'));
  await page.getByTestId('suppliers-create').click();
  await page.getByTestId('suppliers-form-name').fill('Addis Paper');
  await expectTouchTarget(page.getByTestId('suppliers-form-save'));
  await page.getByTestId('suppliers-form-save').click();

  await expect(page.getByText('Addis Paper')).toBeVisible();
  await expectNoHorizontalScroll(page);
});

async function openClients(page: Page) {
  await loginAs(page, 'fm');
  await openNav(page);
  await page.getByTestId('nav-item-clients').click();
  await expect(page).toHaveURL(/\/clients$/);
}

async function openItems(page: Page) {
  await loginAs(page, 'sm');
  await openNav(page);
  await page.getByTestId('nav-item-items').click();
  await expect(page).toHaveURL(/\/items$/);
}

async function openSuppliers(page: Page) {
  await loginAs(page, 'sm');
  await openNav(page);
  await page.getByTestId('nav-item-suppliers').click();
  await expect(page).toHaveURL(/\/suppliers$/);
}
