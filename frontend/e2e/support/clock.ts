import { expect } from '@playwright/test';
import type { APIRequestContext } from '@playwright/test';

export async function setClock(request: APIRequestContext, isoDate: string) {
  const response = await request.post('/api/test/clock', { data: { isoDate } });
  expect(response.status()).toBe(200);
  expect(await response.json()).toMatchObject({ serverToday: isoDate });
}
