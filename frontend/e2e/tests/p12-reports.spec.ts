import ExcelJS from 'exceljs';
import { expect, test } from '@playwright/test';
import type { APIRequestContext } from '@playwright/test';
import { apiAs, loginAs } from '../support/auth';
import { expectNoHorizontalScroll, resetDb, seed } from '../support/helpers';

interface OrderApiDto {
  id: string;
  orderNo: string;
  clientId: string;
  title: string;
  deadline: string;
  priority: string;
  paymentTerms: string;
  depositPercent: number;
  depositGate: string;
  sampleRequired: boolean;
  discount: number;
  rowVersion: number;
  status: string;
  lines: { id: string; kind: string; description: string; quantity: number; unit: string; unitPrice?: number; sizeBreakdown?: Record<string, number> | null }[];
  deliveries?: { id: string }[] | null;
}

async function setClock(request: APIRequestContext, isoDate: string) {
  const res = await request.post('/api/test/clock', { data: { isoDate } });
  expect(res.status()).toBe(200);
}

async function getServerToday(request: APIRequestContext): Promise<string> {
  const headers = await apiAs(request, 'sm');
  const res = await request.get('/api/me', { headers });
  expect(res.status()).toBe(200);
  const data = (await res.json()) as { serverToday: string };
  return data.serverToday;
}

function addDays(isoDate: string, days: number): string {
  const d = new Date(`${isoDate}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() + days);
  return d.toISOString().slice(0, 10);
}

async function getOrder(
  request: APIRequestContext,
  role: 'sm' | 'fm' | 'accountant',
  orderId: string,
): Promise<OrderApiDto> {
  const headers = await apiAs(request, role);
  const res = await request.get(`/api/orders/${orderId}`, { headers });
  expect(res.status()).toBe(200);
  return (await res.json()) as OrderApiDto;
}

test.describe('P12 Dashboards, Reports, Documents and Audit Log', () => {
  test.beforeEach(async ({ request }) => {
    await resetDb(request);
  });

  test('E2E-12-01 manager dashboard shows live counts @P12', async ({ page, request }) => {
    const today = await getServerToday(request);
    await seed(request, 'order-pending-printing');
    await seed(request, 'order-ready-for-delivery');

    const { clientId } = (await seed(request, 'client-basic')) as { clientId: string };
    const fmHeaders = await apiAs(request, 'fm');
    const overdueRes = await request.post('/api/orders', {
      headers: fmHeaders,
      data: {
        clientId,
        title: 'Overdue Banners',
        specifications: null,
        deadline: today,
        priority: 'high',
        paymentTerms: 'onDelivery',
        depositPercent: 0,
        depositGate: 'beforeProduction',
        sampleRequired: false,
        discount: 0,
        lines: [{ kind: 'print', description: 'Vinyl Banner', quantity: 10, unit: 'pcs', unitPrice: 200 }],
      },
    });
    expect(overdueRes.status()).toBe(201);

    await setClock(request, addDays(today, 3));
    await loginAs(page, 'sm');
    await page.goto('/dashboard');

    await expect(page.getByTestId('dash-widget-pending')).toBeVisible();
    await expect(page.getByTestId('dash-widget-pending')).toContainText('2');
    await expect(page.getByTestId('dash-widget-overdue')).toContainText('1');
    await expect(page.getByTestId('dash-widget-ready-for-delivery')).toContainText('1');
    await expect(page.getByTestId('dash-widget-receivables')).toBeVisible();
  });

  test('E2E-12-02 floor dashboard shows only my floor @P12 @floor', async ({ page, request }) => {
    await seed(request, 'order-pending-printing');

    const floorHeaders = await apiAs(request, 'printlead');
    const floorApiRes = await request.get('/api/dashboards/floor', { headers: floorHeaders });
    expect(floorApiRes.status()).toBe(200);
    const floorJson = (await floorApiRes.json()) as { floor: number };
    expect(floorJson.floor).toBe(2);

    await loginAs(page, 'printlead');
    await page.goto('/dashboard');

    await expect(page.getByTestId('dash-widget-open-tickets')).toBeVisible();
    await expect(page.getByTestId('dash-widget-floor-tickets')).toBeVisible();
    await expect(page.getByTestId('dash-widget-receivables')).toHaveCount(0);
    await expect(page.getByText('ETB')).toHaveCount(0);
  });

  test('E2E-12-03 designer dashboard shows queue and revisions @P12', async ({ page, request }) => {
    const { orderId } = (await seed(request, 'order-awaiting-design-approval')) as { orderId: string };
    const order = await getOrder(request, 'fm', orderId);
    const fmHeaders = await apiAs(request, 'fm');
    const revRes = await request.post(`/api/orders/${orderId}/actions/log-design-decision`, {
      headers: fmHeaders,
      data: {
        decision: 'changesRequested',
        clientContact: '0911000001',
        notes: 'Make the logo bigger',
        rowVersion: order.rowVersion,
      },
    });
    expect(revRes.status()).toBe(200);

    await loginAs(page, 'designer1');
    await page.goto('/dashboard');

    await expect(page.getByTestId('dash-widget-queue')).toBeVisible();
    await expect(page.getByTestId('dash-widget-revisions')).toBeVisible();
    await expect(page.getByTestId('dash-widget-designer-queue')).toBeVisible();
    await expect(page.getByTestId('dash-widget-revision-list')).toContainText('Make the logo bigger');
  });

  test('E2E-12-04 receivables ageing report on screen @P12', async ({ page, request }) => {
    const refDate = '2026-11-28';
    await setClock(request, refDate);

    const smHeaders = await apiAs(request, 'sm');
    const { clientId } = (await seed(request, 'client-basic')) as { clientId: string };

    const createCreditOrder = async (title: string, dueDate: string) => {
      const res = await request.post('/api/orders', {
        headers: smHeaders,
        data: {
          clientId,
          title,
          specifications: null,
          deadline: addDays(refDate, 5),
          priority: 'normal',
          paymentTerms: 'credit',
          depositPercent: 0,
          depositGate: 'beforeProduction',
          sampleRequired: false,
          discount: 0,
          lines: [{ kind: 'print', description: title, quantity: 10, unit: 'pcs', unitPrice: 100 }],
        },
      });
      expect(res.status()).toBe(201);
      const created = (await res.json()) as OrderApiDto;
      const creditRes = await request.post(`/api/orders/${created.id}/credit`, {
        headers: smHeaders,
        data: { amount: 1000, dueDate, note: 'Test credit' },
      });
      expect(creditRes.status()).toBe(200);
    };

    await createCreditOrder('Credit 10d', addDays(refDate, -10));
    await createCreditOrder('Credit 45d', addDays(refDate, -45));

    await loginAs(page, 'sm');
    await page.goto('/reports');

    await page.getByTestId('report-select').click();
    await page.locator('.ant-select-item-option', { hasText: /receivables ageing/i }).click();

    await expect(page.getByText('0-30')).toBeVisible();
    await expect(page.getByText('31-60')).toBeVisible();
  });

  test('E2E-12-05 orders report exports to excel @P12 @desktop-only', async ({ page, request }) => {
    await seed(request, 'order-pending-printing');
    await loginAs(page, 'sm');
    await page.goto('/reports');

    const downloadPromise = page.waitForEvent('download');
    await page.getByTestId('report-export-xlsx').click();
    const download = await downloadPromise;

    expect(download.suggestedFilename()).toMatch(/^orders-.*\.xlsx$/);
    const filePath = await download.path();
    expect(filePath).toBeTruthy();

    const workbook = new ExcelJS.Workbook();
    await workbook.xlsx.readFile(filePath!);
    const sheet = workbook.worksheets[0];
    expect(sheet).toBeTruthy();
    const headerRow = sheet.getRow(1).values as (string | null | undefined)[];
    expect(headerRow).toContain('Order No');
    expect(headerRow).toContain('Client');
    expect(sheet.rowCount).toBeGreaterThanOrEqual(2);
  });

  test('E2E-12-06 quotation pdf downloads in Amharic @P12', async ({ page, request }) => {
    const { orderId } = (await seed(request, 'order-quotation-pdf')) as { orderId: string };
    const fmHeaders = await apiAs(request, 'fm');
    const pdfRes = await request.get(`/api/orders/${orderId}/quotation.pdf?lang=am`, {
      headers: fmHeaders,
    });
    expect(pdfRes.status()).toBe(200);
    expect(pdfRes.headers()['content-type']).toContain('application/pdf');
    expect((await pdfRes.body()).byteLength).toBeGreaterThan(100);

    await loginAs(page, 'fm');
    await page.goto(`/orders/${orderId}`);
    await expect(page.getByTestId('order-quotation-pdf')).toBeVisible();
  });

  test('E2E-12-07 delivery note pdf available after delivery @P12', async ({ page, request }) => {
    const { orderId } = (await seed(request, 'order-ready-for-delivery')) as { orderId: string };
    const order = await getOrder(request, 'fm', orderId);
    const fmHeaders = await apiAs(request, 'fm');
    const firstLine = order.lines[0];

    const deliveryRes = await request.post(`/api/orders/${orderId}/actions/record-delivery`, {
      headers: fmHeaders,
      data: {
        lines: [{ orderLineId: firstLine.id, quantity: firstLine.quantity }],
        receiverName: 'Kebede Receiver',
        receiverPhone: '0911223344',
        rowVersion: order.rowVersion,
      },
    });
    expect(deliveryRes.status()).toBe(200);
    const updated = (await deliveryRes.json()) as OrderApiDto;
    const deliveryId = updated.deliveries?.[0]?.id;
    expect(deliveryId).toBeTruthy();

    const noteRes = await request.get(`/api/orders/${orderId}/deliveries/${deliveryId}/note.pdf?lang=en`, {
      headers: fmHeaders,
    });
    expect(noteRes.status()).toBe(200);
    expect(noteRes.headers()['content-type']).toContain('application/pdf');

    await loginAs(page, 'fm');
    await page.goto(`/orders/${orderId}`);
    await expect(page.getByTestId('delivery-note-pdf')).toBeVisible();
  });

  test('E2E-12-08 money reports hidden from floor and designers @P12', async ({ page, request }) => {
    const floorHeaders = await apiAs(request, 'printlead');
    const forbiddenRes = await request.get('/api/reports/sales-by-client', { headers: floorHeaders });
    expect(forbiddenRes.status()).toBe(403);

    const designerHeaders = await apiAs(request, 'designer1');
    const designerForbidden = await request.get('/api/reports/sales-by-client', { headers: designerHeaders });
    expect(designerForbidden.status()).toBe(403);

    await loginAs(page, 'printlead');
    await page.goto('/reports');

    await page.getByTestId('report-select').click();
    await expect(page.locator('.ant-select-item-option').first()).toBeVisible();
    await expect(page.locator('.ant-select-item-option', { hasText: /sales by client/i })).toHaveCount(0);
    await expect(page.locator('.ant-select-item-option', { hasText: /sales by category/i })).toHaveCount(0);
    await expect(page.locator('.ant-select-item-option', { hasText: /payments by method/i })).toHaveCount(0);
    await expect(page.locator('.ant-select-item-option', { hasText: /receivables ageing/i })).toHaveCount(0);
  });

  test('E2E-12-09 audit log records order edit @P12 @desktop-only', async ({ page, request }) => {
    const { orderId } = (await seed(request, 'order-pending-printing')) as { orderId: string };
    const order = await getOrder(request, 'fm', orderId);
    const fmHeaders = await apiAs(request, 'fm');

    const patchRes = await request.patch(`/api/orders/${orderId}`, {
      headers: fmHeaders,
      data: {
        clientId: order.clientId,
        title: 'Updated Flyers Title',
        specifications: { description: 'Full color A4 flyers' },
        deadline: order.deadline,
        priority: order.priority,
        paymentTerms: order.paymentTerms,
        depositPercent: order.depositPercent,
        depositGate: order.depositGate,
        sampleRequired: order.sampleRequired,
        discount: order.discount,
        lines: order.lines.map((l) => ({
          kind: l.kind,
          description: l.description,
          quantity: l.quantity,
          unit: l.unit,
          unitPrice: l.unitPrice ?? 10,
          sizeBreakdown: l.sizeBreakdown ?? null,
        })),
        rowVersion: order.rowVersion,
      },
    });
    expect(patchRes.status()).toBe(200);

    await loginAs(page, 'sm');
    await page.goto('/audit');

    const auditTable = page.getByTestId('audit-table');
    await expect(auditTable).toBeVisible();
    await expect(auditTable).toContainText('A4 Flyers');
    await expect(auditTable).toContainText('Updated Flyers Title');
    await expect(auditTable).toContainText('fm');
  });

  test('E2E-12-10 link a garment order to a printing order @P12', async ({ page, request }) => {
    const { orderId: printOrderId, orderNo: printOrderNo } = (await seed(request, 'order-pending-printing')) as {
      orderId: string;
      orderNo: string;
    };
    const { orderId: garmentOrderId, orderNo: garmentOrderNo } = (await seed(request, 'order-pending-garment')) as {
      orderId: string;
      orderNo: string;
    };

    const fmHeaders = await apiAs(request, 'fm');
    const linkRes = await request.post(`/api/orders/${printOrderId}/links`, {
      headers: fmHeaders,
      data: { linkedOrderId: garmentOrderId },
    });
    expect(linkRes.status()).toBe(201);

    await loginAs(page, 'fm');
    await page.goto(`/orders/${printOrderId}`);
    await expect(page.getByTestId('linked-orders')).toContainText(garmentOrderNo);
    await expect(page.getByTestId('link-order')).toBeVisible();

    await page.goto(`/orders/${garmentOrderId}`);
    await expect(page.getByTestId('linked-orders')).toContainText(printOrderNo);
  });

  test('E2E-12-11 dashboards and reports fit phones @P12', async ({ page, request }) => {
    await seed(request, 'order-pending-printing');
    await loginAs(page, 'sm');

    await page.goto('/dashboard');
    await expect(page.getByTestId('dash-widget-pending')).toBeVisible();
    await expectNoHorizontalScroll(page);

    await page.goto('/reports');
    await expect(page.getByTestId('report-select')).toBeVisible();
    await expectNoHorizontalScroll(page);

    const filterTrigger = page.getByTestId('report-filters-trigger');
    if (await filterTrigger.isVisible()) {
      await filterTrigger.click();
      await expect(page.getByTestId('report-filters')).toBeVisible();
      await expectNoHorizontalScroll(page);
    }
  });
});
