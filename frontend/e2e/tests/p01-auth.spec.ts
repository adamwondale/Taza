import { expect, test } from '@playwright/test';
import type { Page } from '@playwright/test';
import en from '../../src/providers/locales/en.json' with { type: 'json' };
import { apiAs, loginAs, logout, testPassword } from '../support/auth';
import { setClock } from '../support/clock';
import { expectNoHorizontalScroll, expectProblem, expectTouchTarget, openNav, resetDb } from '../support/helpers';

test.beforeEach(async ({ request }) => {
  await resetDb(request);
});

test('user logs in and lands on dashboard @P01', async ({ page }) => {
  // E2E-01-01
  await page.goto('/login');
  await expectTouchTarget(page.getByTestId('login-submit'));
  await loginAs(page, 'fm');
  await expect(page.getByTestId('user-menu')).toContainText('fm');
  await expectNoHorizontalScroll(page);
});

test('wrong password shows translated error @P01', async ({ page }) => {
  // E2E-01-02
  await submitInvalidLogin(page, 'fm', 'WrongPassword!');
  const messages: { errors: Record<string, unknown> } = en;
  const translatedError = messages.errors.AUTH_INVALID_CREDENTIALS;
  if (typeof translatedError !== 'string') {
    throw new Error('The invalid credentials translation is missing.');
  }
  await expect(page.getByTestId('login-error')).toContainText(translatedError);
  await expectNoHorizontalScroll(page);
});

test('logout returns to login and protects routes @P01', async ({ page }) => {
  // E2E-01-03
  await loginAs(page, 'sm');
  await logout(page);
  await page.goto('/dashboard');
  await expect(page).toHaveURL(/\/login$/);
  await expectNoHorizontalScroll(page);
});

test('floor operator menu hides office items @P01 @floor', async ({ page }) => {
  // E2E-01-04
  await loginAs(page, 'printop');
  await openNav(page);
  await expect(page.getByTestId('nav-item-users')).toHaveCount(0);
  await expect(page.getByTestId('nav-item-orders')).toHaveCount(0);
  await expect(page.getByTestId('nav-item-floor')).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('second manager sees users admin @P01', async ({ page }) => {
  // E2E-01-05
  await loginAs(page, 'sm');
  await openNav(page);
  await expect(page.getByTestId('nav-item-users')).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('forbidden api call returns 403 @P01 @api', async ({ request }) => {
  // E2E-01-06
  const headers = await apiAs(request, 'printop');
  await expectProblem(await request.get('/api/users', { headers }), 403, 'AUTH_FORBIDDEN');
});

test('unauthenticated api call returns 401 @P01 @api', async ({ request }) => {
  // E2E-01-07
  await expectProblem(await request.get('/api/users'), 401, 'AUTH_UNAUTHENTICATED');
});

test('login is rate limited after five failures @P01 @api', async ({ request }) => {
  // E2E-01-08
  const data = { userName: 'designer1', password: 'WrongPassword!' };
  for (let attempt = 0; attempt < 5; attempt++) {
    await expectProblem(await request.post('/api/auth/login', { data }), 401, 'AUTH_INVALID_CREDENTIALS');
  }
  const limited = await request.post('/api/auth/login', { data });
  await expectProblem(limited, 429, 'AUTH_RATE_LIMITED');
  expect(Number(limited.headers()['retry-after'])).toBeGreaterThan(0);
});

test('admin creates a user who can then log in @P01', async ({ page }) => {
  // E2E-01-09
  await openUsers(page);
  await expectTouchTarget(page.getByTestId('users-create'));
  await page.getByTestId('users-create').click();
  await page.getByTestId('users-form-name').fill('New Operator');
  await page.getByTestId('users-form-username').fill('newop');
  await page.getByTestId('users-form-role').click();
  await page.getByRole('option', { name: 'Print Operator', exact: true }).click();
  const floor = page.getByTestId('users-form-floor');
  if (await floor.isEnabled()) {
    await floor.click();
    await page.getByRole('option', { name: /^2\b/ }).click();
  }
  await page.getByTestId('users-form-password').fill(testPassword);
  await expectTouchTarget(page.getByTestId('users-form-save'));
  await page.getByTestId('users-form-save').click();

  await expect(page.getByText('newop', { exact: true })).toBeVisible();
  await expectNoHorizontalScroll(page);
  await logout(page);
  await loginAs(page, 'newop');
  await expectNoHorizontalScroll(page);
});

test('deactivated user cannot log in @P01', async ({ page, request }) => {
  // E2E-01-10
  const headers = await apiAs(request, 'garmentop');
  expect((await request.get('/api/me', { headers })).status()).toBe(200);
  await openUsers(page);
  const user = page.locator('tr, [data-testid="user-card"]').filter({ hasText: 'garmentop' });
  await user.getByTestId('user-deactivate').click();
  const deactivation = page.waitForResponse(response =>
    response.url().endsWith('/deactivate') && response.request().method() === 'POST');
  await page.getByTestId('user-deactivate-confirm').click();
  expect((await deactivation).status()).toBe(204);
  await expectProblem(await request.get('/api/me', { headers }), 401, 'AUTH_UNAUTHENTICATED');
  await logout(page);
  await submitInvalidLogin(page, 'garmentop', testPassword);
  await expectNoHorizontalScroll(page);
});

test('language switch changes interface to Amharic and persists @P01', async ({ page }) => {
  // E2E-01-11
  await loginAs(page, 'fm');
  const languageSwitch = page.getByTestId('lang-switch');
  await expectTouchTarget(languageSwitch);
  await languageSwitch.click();
  await expect(languageSwitch).toHaveText('EN');
  await expect(page.getByText('ታዛ', { exact: true }).first()).toBeVisible();
  await page.reload();
  await expect(page).toHaveURL(/\/dashboard$/);
  await expect(languageSwitch).toHaveText('EN');
  await expect(page.getByText('ታዛ', { exact: true }).first()).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('dates show both calendars @P01', async ({ page, request }) => {
  // E2E-01-12
  await setClock(request, '2026-11-28');
  await loginAs(page, 'fm');
  const today = page.getByTestId('dashboard-today');
  await expect(today).toContainText(/Hidar 19, 2019|ኅዳር 19, 2019/);
  await expect(today).toContainText('28 Nov 2026');
  await expectNoHorizontalScroll(page);
});

test('users list becomes cards on small screens @P01', async ({ page }, testInfo) => {
  // E2E-01-13
  await openUsers(page);
  if (testInfo.project.name === 'mobile' || testInfo.project.name === 'small') {
    await expect(page.getByTestId('user-card').first()).toBeVisible();
    await expect(page.getByRole('table')).toHaveCount(0);
  } else {
    await expect(page.getByRole('table')).toBeVisible();
    await expect(page.getByText('garmentop', { exact: true })).toBeVisible();
  }
  await expectNoHorizontalScroll(page);
});

async function openUsers(page: Page) {
  await loginAs(page, 'sm');
  await openNav(page);
  await page.getByTestId('nav-item-users').click();
  await expect(page).toHaveURL(/\/users$/);
}

async function submitInvalidLogin(page: Page, userName: string, password: string) {
  await page.goto('/login');
  await page.getByTestId('login-username').fill(userName);
  await page.getByTestId('login-password').fill(password);
  await page.getByTestId('login-submit').click();
  await expect(page.getByTestId('login-error')).toBeVisible();
  await expect(page).toHaveURL(/\/login$/);
}
