import { expect } from '@playwright/test';
import type { APIRequestContext, Page } from '@playwright/test';

export const testPassword = 'Test@12345';

export async function loginAs(page: Page, userName: string, password = testPassword) {
  await page.goto('/login');
  await page.getByTestId('login-username').fill(userName);
  await page.getByTestId('login-password').fill(password);
  await page.getByTestId('login-submit').click();
  await expect(page).toHaveURL(/\/dashboard$/);
  await expect(page.getByTestId('user-menu')).toBeVisible();
}

export async function apiAs(request: APIRequestContext, userName: string, password = testPassword) {
  const response = await request.post('/api/auth/login', { data: { userName, password } });
  expect(response.status()).toBe(200);
  const body: unknown = await response.json();
  if (typeof body !== 'object' || body === null || !('accessToken' in body)
      || typeof body.accessToken !== 'string' || !body.accessToken) {
    throw new Error('Login response did not contain an access token.');
  }

  return { Authorization: `Bearer ${body.accessToken}` };
}

export async function logout(page: Page) {
  await page.getByTestId('user-menu').click();
  await page.getByTestId('logout').click();
  await expect(page).toHaveURL(/\/login$/);
}
