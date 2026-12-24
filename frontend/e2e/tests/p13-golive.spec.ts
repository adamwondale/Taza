import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { expect, test } from '@playwright/test';
import { apiAs, loginAs, logout } from '../support/auth';
import { expectNoHorizontalScroll, openNav, resetDb, seed } from '../support/helpers';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const fixturesDir = path.resolve(__dirname, '../fixtures');
const XLSX_MIME = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet';

interface ImportResultDto {
  dryRun: boolean;
  totalRows: number;
  importedCount: number;
  errors: Array<{ row: number; field: string; message: string }>;
}

interface StockBalanceDto {
  itemCode: string;
  locationCode: string;
  onHand: number;
  reserved: number;
}

interface StockMovementDto {
  itemCode: string;
  locationCode: string;
  type: string;
  quantity: number;
  reference?: string | null;
}

const ALL_ROLES = [
  'sm',
  'fm',
  'designer1',
  'accountant',
  'printlead',
  'printop',
  'garmentlead',
  'garmentop',
  'admin',
] as const;

test.describe('P13 Hardening and Go-Live', () => {
  test.beforeEach(async ({ request }) => {
    await resetDb(request);
  });

  test('E2E-13-15 client import dry run then import @P13', async ({ request }) => {
    const smHeaders = await apiAs(request, 'sm');
    const invalidBuffer = await readFile(path.join(fixturesDir, 'clients-invalid.xlsx'));
    const validBuffer = await readFile(path.join(fixturesDir, 'clients.xlsx'));

    const dryRunRes = await request.post('/api/import/clients?dryRun=true', {
      headers: smHeaders,
      multipart: {
        file: {
          name: 'clients-invalid.xlsx',
          mimeType: XLSX_MIME,
          buffer: invalidBuffer,
        },
      },
    });
    expect(dryRunRes.status()).toBe(200);
    const dryRunBody = (await dryRunRes.json()) as ImportResultDto;
    expect(dryRunBody.dryRun).toBe(true);
    expect(dryRunBody.totalRows).toBe(20);
    expect(dryRunBody.importedCount).toBe(0);
    expect(dryRunBody.errors.some((e) => e.row === 4 && e.field === 'phone')).toBe(true);

    const afterDryRunRes = await request.get('/api/clients?pageSize=50', { headers: smHeaders });
    expect(afterDryRunRes.status()).toBe(200);
    const afterDryRun = (await afterDryRunRes.json()) as { total?: number; items: unknown[] };
    expect(afterDryRun.items).toHaveLength(0);

    const importRes = await request.post('/api/import/clients?dryRun=false', {
      headers: smHeaders,
      multipart: {
        file: {
          name: 'clients.xlsx',
          mimeType: XLSX_MIME,
          buffer: validBuffer,
        },
      },
    });
    expect(importRes.status()).toBe(200);
    const importBody = (await importRes.json()) as ImportResultDto;
    expect(importBody.dryRun).toBe(false);
    expect(importBody.totalRows).toBe(20);
    expect(importBody.importedCount).toBe(20);
    expect(importBody.errors).toHaveLength(0);

    const afterImportRes = await request.get('/api/clients?pageSize=50', { headers: smHeaders });
    expect(afterImportRes.status()).toBe(200);
    const afterImport = (await afterImportRes.json()) as { total?: number; items: unknown[] };
    expect(afterImport.items).toHaveLength(20);
  });

  test('E2E-13-16 opening stock import @P13', async ({ request }) => {
    await seed(request, 'items-basic');
    const smHeaders = await apiAs(request, 'sm');
    const buffer = await readFile(path.join(fixturesDir, 'opening-stock.xlsx'));

    const importRes = await request.post('/api/import/opening-stock?dryRun=false', {
      headers: smHeaders,
      multipart: {
        file: {
          name: 'opening-stock.xlsx',
          mimeType: XLSX_MIME,
          buffer,
        },
      },
    });
    expect(importRes.status()).toBe(200);
    const body = (await importRes.json()) as ImportResultDto;
    expect(body.dryRun).toBe(false);
    expect(body.totalRows).toBe(2);
    expect(body.importedCount).toBe(2);
    expect(body.errors).toHaveLength(0);

    const balancesRes = await request.get('/api/stock', { headers: smHeaders });
    expect(balancesRes.status()).toBe(200);
    const balances = (await balancesRes.json()) as StockBalanceDto[];
    const paper = balances.find((b) => b.itemCode === 'PAPER-A4-80' && b.locationCode === 'STORE_2F');
    const fabric = balances.find((b) => b.itemCode === 'FABRIC-COTTON' && b.locationCode === 'STORE_6F');
    expect(paper?.onHand).toBe(500);
    expect(fabric?.onHand).toBe(120);

    const movementsRes = await request.get('/api/stock/movements', { headers: smHeaders });
    expect(movementsRes.status()).toBe(200);
    const movements = (await movementsRes.json()) as StockMovementDto[];
    expect(movements.some((m) => m.reference === 'OPENING' && m.quantity === 500)).toBe(true);
    expect(movements.some((m) => m.reference === 'OPENING' && m.quantity === 120)).toBe(true);
  });

  test('E2E-13-17 app is installable @P13', async ({ page, request }) => {
    await page.goto('/login');
    const manifestLink = page.locator('link[rel="manifest"]');
    await expect(manifestLink).toHaveCount(1);
    const manifestHref = await manifestLink.getAttribute('href');
    expect(manifestHref).toBeTruthy();

    const manifestRes = await request.get(manifestHref!);
    expect(manifestRes.status()).toBe(200);
    const manifest = (await manifestRes.json()) as { name?: string; display?: string; icons?: unknown[] };
    expect(manifest.name).toBe('Taza');
    expect(manifest.display).toBe('standalone');
    expect((manifest.icons ?? []).length).toBeGreaterThanOrEqual(2);

    const swRegistered = await page.evaluate(async () => {
      if (!('serviceWorker' in navigator)) {
        return false;
      }
      const reg = await navigator.serviceWorker.register('/sw.js', { scope: '/' });
      return Boolean(reg.scope);
    });
    expect(swRegistered).toBe(true);
  });

  test('E2E-13-18 security headers present @P13 @api', async ({ request }) => {
    for (const url of ['/', '/api/health']) {
      const res = await request.get(url);
      expect(res.status(), `${url} status`).toBe(200);
      const headers = res.headers();
      expect(headers['x-content-type-options'], `${url} nosniff`).toBe('nosniff');
      expect(headers['content-security-policy'], `${url} CSP`).toContain("frame-ancestors 'none'");
    }

    // Verify login rate limiting returns HTTP 429 on repeated failures.
    let saw429 = false;
    for (let i = 0; i < 12; i += 1) {
      const res = await request.post('/api/auth/login', {
        data: { userName: 'sm', password: 'WrongPassword!123' },
      });
      if (res.status() === 429) {
        saw429 = true;
        break;
      }
    }
    expect(saw429, 'Expected login rate limiter to return HTTP 429').toBe(true);
  });

  test('E2E-13-19 no page scrolls horizontally anywhere @P13 @floor', async ({ page, request }) => {
    test.setTimeout(120_000);
    await seed(request, 'order-ready-for-delivery');

    for (const role of ALL_ROLES) {
      await loginAs(page, role);
      await expectNoHorizontalScroll(page);

      await openNav(page);
      const menuLinks = page.locator('[data-testid^="nav-item-"]');
      const hrefs = await menuLinks.evaluateAll((els) =>
        els
          .map((el) => el.getAttribute('href'))
          .filter((href): href is string => Boolean(href)),
      );
      const uniqueHrefs = Array.from(new Set(hrefs));
      expect(uniqueHrefs.length, `Expected menu routes for ${role}`).toBeGreaterThan(0);

      for (const href of uniqueHrefs) {
        await page.goto(href);
        await page.waitForLoadState('networkidle');
        await expectNoHorizontalScroll(page);
      }

      await page.goto('/dashboard');
      await expect(page.getByTestId('user-menu')).toBeVisible();
      await logout(page);
    }
  });
});
