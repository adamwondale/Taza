import { expect, test } from '@playwright/test';
import type { APIRequestContext, APIResponse, Locator, Page } from '@playwright/test';

export async function expectNoHorizontalScroll(page: Page) {
  const { content, viewport } = await page.evaluate(() => ({
    content: document.documentElement.scrollWidth,
    viewport: window.innerWidth,
  }));
  expect(content, `Content width ${content}px exceeds viewport width ${viewport}px`).toBeLessThanOrEqual(viewport);
}

export async function expectTouchTarget(locator: Locator) {
  if (!test.info().project.use.hasTouch) {
    return;
  }
  const box = await locator.boundingBox();
  expect(box?.width, 'touch target width').toBeGreaterThanOrEqual(44);
  expect(box?.height, 'touch target height').toBeGreaterThanOrEqual(44);
}

export async function resetDb(request: APIRequestContext) {
  const response = await request.post('/api/test/reset');
  expect(response.status()).toBe(204);
}

export async function seed(request: APIRequestContext, scenario: string): Promise<Record<string, unknown>> {
  const response = await request.post(`/api/test/seed/${encodeURIComponent(scenario)}`);
  expect(response.status()).toBe(200);
  return await response.json() as Record<string, unknown>;
}

export async function expectProblem(response: APIResponse, status: number, code: string) {
  expect(response.status()).toBe(status);
  expect(response.headers()['content-type']).toContain('application/problem+json');
  expect(await response.json()).toMatchObject({ code });
}

export async function openNav(page: Page) {
  const trigger = page.getByTestId('nav-menu-button');
  await expect(page.getByTestId('nav-sider').or(trigger)).toBeVisible();
  if (await trigger.isVisible()) {
    await expectTouchTarget(trigger);
    await trigger.click();
    await expect(page.getByTestId('nav-drawer')).toBeVisible();
  }
}
