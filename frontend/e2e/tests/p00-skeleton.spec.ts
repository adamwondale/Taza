import { expect, test } from '@playwright/test';
import { expectNoHorizontalScroll, expectProblem, openNav } from '../support/helpers';

test('health endpoint reports ok @P00 @api', async ({ request }) => {
  // E2E-00-01
  const response = await request.get('/api/health');
  expect(response.status()).toBe(200);
  expect(await response.json()).toMatchObject({ status: 'ok', version: expect.stringMatching(/\S/) });
});

test('readiness reports database connected @P00 @api', async ({ request }) => {
  // E2E-00-02
  const response = await request.get('/api/health/ready');
  expect(response.status()).toBe(200);
  expect(await response.json()).toMatchObject({ status: 'ready' });
});

test('root redirects to login page with logo @P00', async ({ page }) => {
  // E2E-00-03
  await page.goto('/');
  await expect(page).toHaveURL(/\/login$/);
  await expect(page.getByTestId('login-logo')).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Taza', exact: true })).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('unknown api route returns problem details @P00 @api', async ({ request }) => {
  // E2E-00-04
  await expectProblem(await request.get('/api/does-not-exist'), 404, 'NOT_FOUND');
});

test('layout shell uses drawer navigation below large screens @P00', async ({ page }, testInfo) => {
  // E2E-00-05
  await page.goto('/_shell');
  const sider = page.getByTestId('nav-sider');
  const menu = page.getByTestId('nav-menu-button');
  if (testInfo.project.name === 'desktop') {
    await expect(sider).toBeVisible();
    await expect(menu).toBeHidden();
  } else {
    await expect(sider).toBeHidden();
    await expect(menu).toBeVisible();
    await openNav(page);
  }
  await expectNoHorizontalScroll(page);
});
