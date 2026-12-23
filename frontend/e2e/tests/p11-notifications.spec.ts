import { expect, test } from '@playwright/test';
import type { APIRequestContext, Page } from '@playwright/test';
import { apiAs, loginAs, logout } from '../support/auth';
import { expectNoHorizontalScroll, openNav, resetDb, seed } from '../support/helpers';

const TINY_PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
  'base64',
);

interface SeedReadyOrderResult {
  clientId: string;
  orderId: string;
  orderNo: string;
}

interface OrderApiDto {
  id: string;
  orderNo: string;
  status: string;
  deadline: string;
  rowVersion: number;
}

interface TicketApiDto {
  id: string;
  orderId: string;
  type: 'sample' | 'mass';
  floor: number;
  status: string;
  rowVersion: number;
  targetQty?: number;
}

interface NotificationDto {
  id: string;
  type: string;
  title: string;
  body: string;
  isRead: boolean;
}

interface OutboxItemDto {
  id: string;
  userId: string;
  eventType: string;
  channel: string;
  title: string;
  body: string;
  telegramChatId: number | null;
  status: string;
}

async function getMe(
  request: APIRequestContext,
  role: 'sm' | 'fm' | 'accountant' | 'printlead' | 'printop' | 'garmentop',
) {
  const headers = await apiAs(request, role);
  const res = await request.get('/api/me', { headers });
  expect(res.status()).toBe(200);
  return (await res.json()) as { id: string; serverToday: string; telegramLinked?: boolean };
}

async function linkTelegramViaWebhook(
  request: APIRequestContext,
  role: 'sm' | 'fm' | 'accountant' | 'printlead' | 'printop',
  chatId: number,
) {
  const headers = await apiAs(request, role);
  const linkRes = await request.post('/api/me/telegram-link', { headers });
  expect(linkRes.status()).toBe(200);
  const { deepLink } = (await linkRes.json()) as { deepLink: string };
  expect(deepLink).toMatch(/https:\/\/t\.me\/.+\?start=.+/);

  const token = new URL(deepLink).searchParams.get('start');
  expect(token).toBeTruthy();

  const webhookRes = await request.post('/api/telegram/webhook', {
    data: {
      message: {
        text: `/start ${token}`,
        chat: { id: chatId },
      },
    },
  });
  expect(webhookRes.status()).toBe(200);
  expect(await webhookRes.json()).toMatchObject({ ok: true, linked: true });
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

async function authorizeReadyOrderViaApi(request: APIRequestContext, orderId: string) {
  const smHeaders = await apiAs(request, 'sm');
  const order = await getOrder(request, 'sm', orderId);
  const res = await request.post(`/api/orders/${orderId}/actions/authorize-mass-production`, {
    headers: smHeaders,
    data: { rowVersion: order.rowVersion },
  });
  expect(res.status()).toBe(200);
}

async function getOrderTickets(
  request: APIRequestContext,
  lead: 'printlead' | 'garmentlead',
  orderId: string,
): Promise<TicketApiDto[]> {
  const headers = await apiAs(request, lead);
  const res = await request.get(`/api/tickets?orderId=${orderId}&type=mass`, { headers });
  expect(res.status()).toBe(200);
  const body = (await res.json()) as TicketApiDto[] | { items: TicketApiDto[] };
  return Array.isArray(body) ? body : body.items;
}

async function assignTicketViaApi(
  request: APIRequestContext,
  lead: 'printlead' | 'garmentlead',
  operatorUsername: 'printop' | 'garmentop',
  ticketId: string,
  rowVersion: number,
) {
  const leadHeaders = await apiAs(request, lead);
  const opMe = await getMe(request, operatorUsername);
  const assignRes = await request.post(`/api/tickets/${ticketId}/assign`, {
    headers: leadHeaders,
    data: { userIds: [opMe.id], rowVersion },
  });
  expect(assignRes.status()).toBe(200);
  return (await assignRes.json()) as TicketApiDto;
}

async function completeMassTicketViaApi(request: APIRequestContext, orderId: string) {
  const tickets = await getOrderTickets(request, 'printlead', orderId);
  expect(tickets.length).toBeGreaterThanOrEqual(1);
  let ticket = tickets[0];
  ticket = await assignTicketViaApi(request, 'printlead', 'printop', ticket.id, ticket.rowVersion);

  const opHeaders = await apiAs(request, 'printop');
  const startRes = await request.post(`/api/tickets/${ticket.id}/status`, {
    headers: opHeaders,
    data: { status: 'inProgress', rowVersion: ticket.rowVersion },
  });
  expect(startRes.status()).toBe(200);
  ticket = (await startRes.json()) as TicketApiDto;

  const outputRes = await request.post(`/api/tickets/${ticket.id}/outputs`, {
    headers: opHeaders,
    data: { goodQty: ticket.targetQty ?? 1000, wasteQty: 0, rowVersion: ticket.rowVersion },
  });
  expect(outputRes.status()).toBe(200);
  ticket = (await outputRes.json()) as TicketApiDto;

  const leadHeaders = await apiAs(request, 'printlead');
  const completeRes = await request.post(`/api/tickets/${ticket.id}/complete`, {
    headers: leadHeaders,
    data: { rowVersion: ticket.rowVersion },
  });
  expect(completeRes.status()).toBe(200);
}

async function createAndApproveDamageViaApi(
  request: APIRequestContext,
  paperId: string,
  quantity: number,
  reason: string,
) {
  const smHeaders = await apiAs(request, 'sm');
  const leadHeaders = await apiAs(request, 'printlead');

  const fileRes = await request.post('/api/files', {
    headers: leadHeaders,
    multipart: {
      file: { name: 'damage.png', mimeType: 'image/png', buffer: TINY_PNG },
    },
  });
  expect(fileRes.status()).toBe(201);
  const fileBody = (await fileRes.json()) as { id: string };

  const dmgRes = await request.post('/api/stock/damage-requests', {
    headers: leadHeaders,
    data: {
      itemId: paperId,
      locationCode: 'STORE_2F',
      quantity,
      reason,
      photoFileId: fileBody.id,
    },
  });
  expect(dmgRes.status()).toBe(201);
  const dmgBody = (await dmgRes.json()) as { id: string };

  const approveRes = await request.post(`/api/stock/damage-requests/${dmgBody.id}/decision`, {
    headers: smHeaders,
    data: { decision: 'approve' },
  });
  expect(approveRes.status()).toBe(200);
}

async function listOutbox(request: APIRequestContext, params?: Record<string, string>): Promise<OutboxItemDto[]> {
  const qs = params ? '?' + new URLSearchParams(params).toString() : '';
  const res = await request.get(`/api/test/outbox${qs}`);
  expect(res.status()).toBe(200);
  return (await res.json()) as OutboxItemDto[];
}

async function listNotificationsApi(
  request: APIRequestContext,
  role: 'sm' | 'fm' | 'accountant' | 'printlead' | 'printop',
): Promise<NotificationDto[]> {
  const headers = await apiAs(request, role);
  const res = await request.get('/api/notifications', { headers });
  expect(res.status()).toBe(200);
  return (await res.json()) as NotificationDto[];
}

async function openProfile(page: Page) {
  await openNav(page);
  await page.getByTestId('nav-item-profile').click();
  await expect(page).toHaveURL(/\/profile$/);
}

test.describe('P11 notifications', () => {
  test.beforeEach(async ({ request }) => {
    await resetDb(request);
  });

  test('E2E-11-01 real-time alert reaches supervisor without refresh @P11', async ({ page, browser, request }) => {
    const seeded = (await seed(request, 'order-sample-approved-ready')) as unknown as SeedReadyOrderResult;
    await authorizeReadyOrderViaApi(request, seeded.orderId);

    // Page A: SM logged in on dashboard
    await loginAs(page, 'sm');
    await expect(page).toHaveURL(/\/dashboard$/);

    const beforeText = await page.getByTestId('notif-count').count() > 0
      ? Number(await page.getByTestId('notif-count').textContent())
      : 0;

    // Wait briefly for SignalR negotiation to settle on page A
    await page.waitForTimeout(500);

    // Page B: Print lead completes production in parallel
    const leadContext = await browser.newContext();
    try {
      await completeMassTicketViaApi(leadContext.request, seeded.orderId);
    } finally {
      await leadContext.close();
    }

    // Page A badge count increments within 5 seconds without reload
    await expect(page.getByTestId('notif-count')).toBeVisible({ timeout: 5000 });
    await expect.poll(
      async () => Number((await page.getByTestId('notif-count').textContent()) ?? '0'),
      { timeout: 5000 },
    ).toBeGreaterThan(beforeText);

    await page.getByTestId('notif-bell').click();
    const drawer = page.getByTestId('notif-drawer');
    await expect(drawer).toBeVisible();
    await expect(drawer.getByTestId('notif-item').first()).toContainText(/Production completed/i);
  });

  test('E2E-11-02 telegram message queued for linked users with right content @P11 @api', async ({ request }) => {
    const seeded = (await seed(request, 'order-sample-approved-ready')) as unknown as SeedReadyOrderResult;
    const smMe = await getMe(request, 'sm');
    await linkTelegramViaWebhook(request, 'sm', 9001001);

    await authorizeReadyOrderViaApi(request, seeded.orderId);
    await completeMassTicketViaApi(request, seeded.orderId);

    const outbox = await listOutbox(request, { channel: 'telegram', userId: smMe.id });
    const match = outbox.find(
      (item) => item.eventType === 'production_completed' && item.telegramChatId === 9001001,
    );
    expect(match).toBeDefined();
    expect(match!.body).toContain(seeded.orderNo);
    expect(match!.body).toContain(`/orders/${seeded.orderId}`);
  });

  test('E2E-11-03 operator telegram message has no amounts @P11 @api', async ({ request }) => {
    const seeded = (await seed(request, 'order-sample-approved-ready')) as unknown as SeedReadyOrderResult;
    const opMe = await getMe(request, 'printop');
    await linkTelegramViaWebhook(request, 'printop', 9001002);

    await authorizeReadyOrderViaApi(request, seeded.orderId);
    const tickets = await getOrderTickets(request, 'printlead', seeded.orderId);
    await assignTicketViaApi(request, 'printlead', 'printop', tickets[0].id, tickets[0].rowVersion);

    const outbox = await listOutbox(request, { channel: 'telegram', userId: opMe.id });
    expect(outbox.length).toBeGreaterThanOrEqual(1);
    for (const item of outbox) {
      expect(item.body).not.toContain('ETB');
      expect(item.title).not.toContain('ETB');
    }
  });

  test('E2E-11-04 AT-14 low stock alert sent once @P11', async ({ page, request }) => {
    const seeded = await seed(request, 'stock-paper-1200');
    const paperId = String(seeded.paperId);
    const smMe = await getMe(request, 'sm');
    await linkTelegramViaWebhook(request, 'sm', 9001003);

    // stock-paper-1200 starts at 1200 with reorder 200 -> drop 1000 reaches reorder (Low), then 10 more stays Low
    await createAndApproveDamageViaApi(request, paperId, 1000, 'Drop to reorder level');
    await createAndApproveDamageViaApi(request, paperId, 10, 'Still low');

    const telegramLow = (await listOutbox(request, {
      channel: 'telegram',
      userId: smMe.id,
      eventType: 'stock.low',
    }));
    expect(telegramLow).toHaveLength(1);

    await loginAs(page, 'sm');
    await page.getByTestId('notif-bell').click();
    const drawer = page.getByTestId('notif-drawer');
    await expect(drawer).toBeVisible();
    await expect(drawer.getByText('Low stock PAPER-A4-80', { exact: true })).toHaveCount(1);
  });

  test('E2E-11-05 deadline reminder after clock moves @P11', async ({ request }) => {
    const seeded = await seed(request, 'order-pending-printing');
    const orderId = String(seeded.orderId);
    const order = await getOrder(request, 'sm', orderId);

    // Compute D-2 from order.deadline and set clock to 08:00 EAT (05:00 UTC)
    const deadlineDate = new Date(`${order.deadline}T05:00:00Z`);
    deadlineDate.setUTCDate(deadlineDate.getUTCDate() - 2);
    const clockRes = await request.post('/api/test/clock', {
      data: { utcNow: deadlineDate.toISOString() },
    });
    expect(clockRes.status()).toBe(200);

    const jobRes = await request.post('/api/test/jobs/reminders');
    expect(jobRes.status()).toBe(200);

    for (const role of ['fm', 'sm'] as const) {
      const list = await listNotificationsApi(request, role);
      const reminder = list.find(
        (n) => n.type === 'deadline_in_two_days' || /due in 2 days/i.test(n.title + ' ' + n.body),
      );
      expect(reminder, `Expected deadline reminder for ${role}`).toBeDefined();
    }
  });

  test('E2E-11-06 client decision reminder after three days @P11', async ({ request }) => {
    await seed(request, 'order-awaiting-design-approval');
    const smMe = await getMe(request, 'sm');

    // Move clock forward +3 days (12:00 UTC safely exceeds 72h after seeded proof share) and run reminders job
    const target = new Date(`${smMe.serverToday}T12:00:00Z`);
    target.setUTCDate(target.getUTCDate() + 3);
    const clockRes = await request.post('/api/test/clock', {
      data: { utcNow: target.toISOString() },
    });
    expect(clockRes.status()).toBe(200);

    const jobRes = await request.post('/api/test/jobs/reminders');
    expect(jobRes.status()).toBe(200);

    const fmNotifications = await listNotificationsApi(request, 'fm');
    const reminder = fmNotifications.find((n) => n.type === 'client_decision_pending');
    expect(reminder).toBeDefined();
  });

  test('E2E-11-07 muting non-critical but not critical types @P11', async ({ page }) => {
    await loginAs(page, 'sm');
    await openProfile(page);

    const orderCreatedSwitch = page.getByTestId('mute-order_created');
    const prodCompletedSwitch = page.getByTestId('mute-production_completed');

    await expect(orderCreatedSwitch).toBeVisible();
    await expect(orderCreatedSwitch).toBeEnabled();
    await orderCreatedSwitch.click();
    await expect(orderCreatedSwitch).toHaveAttribute('aria-checked', 'true');
    await expect(page.getByText(/Notification preferences saved/i)).toBeVisible();

    await expect(prodCompletedSwitch).toBeVisible();
    await expect(prodCompletedSwitch).toBeDisabled();
    await prodCompletedSwitch.hover({ force: true });
    await expect(page.getByText(/Critical notifications cannot be muted/i)).toBeVisible();
  });

  test('E2E-11-08 mark all read clears badge @P11', async ({ page, request }) => {
    // Generate 3 unread notifications for SM: stock.low, stock.out, and deadline_in_two_days
    const seeded = await seed(request, 'stock-paper-1200');
    const paperId = String(seeded.paperId);
    await createAndApproveDamageViaApi(request, paperId, 1000, 'Drop to low'); // 1: stock.low
    await createAndApproveDamageViaApi(request, paperId, 200, 'Drop to out'); // 2: stock.out

    const pendingOrder = await seed(request, 'order-pending-printing');
    const order = await getOrder(request, 'sm', String(pendingOrder.orderId));
    const reminderTime = new Date(`${order.deadline}T05:00:00Z`);
    reminderTime.setUTCDate(reminderTime.getUTCDate() - 2);
    const clockRes = await request.post('/api/test/clock', {
      data: { utcNow: reminderTime.toISOString() },
    });
    expect(clockRes.status()).toBe(200);
    const jobRes = await request.post('/api/test/jobs/reminders');
    expect(jobRes.status()).toBe(200); // 3: deadline_in_two_days

    await loginAs(page, 'sm');
    await expect(page.getByTestId('notif-count')).toBeVisible();
    expect(Number(await page.getByTestId('notif-count').textContent())).toBeGreaterThanOrEqual(3);

    await page.getByTestId('notif-bell').click();
    const drawer = page.getByTestId('notif-drawer');
    await expect(drawer).toBeVisible();
    await page.getByTestId('notif-mark-all').click();

    await expect(page.getByTestId('notif-count')).toBeHidden();
  });

  test('E2E-11-09 telegram linking flow in profile @P11', async ({ page }) => {
    await loginAs(page, 'fm');
    await openProfile(page);

    await page.getByRole('button', { name: /Generate Telegram link/i }).click();
    const linkBlock = page.getByTestId('telegram-link');
    await expect(linkBlock).toBeVisible();
    await expect(linkBlock.locator('a')).toHaveAttribute('href', /^https:\/\/t\.me\//);

    const projectName = test.info().project.name;
    const isDesktop = projectName === 'desktop' || projectName === 'tablet';
    if (isDesktop) {
      await expect(page.getByTestId('telegram-qr')).toBeVisible();
    } else {
      await expect(page.getByTestId('telegram-qr')).toBeHidden();
    }

    await expectNoHorizontalScroll(page);
    await logout(page);
  });

  test('E2E-11-10 notifications drawer fits phones @P11 @floor', async ({ page, request }) => {
    const seeded = await seed(request, 'stock-paper-1200');
    await createAndApproveDamageViaApi(
      request,
      String(seeded.paperId),
      1000,
      'Trigger a long notification message that must wrap cleanly on 360px phones',
    );

    await loginAs(page, 'sm');
    await page.getByTestId('notif-bell').click();
    const drawer = page.getByTestId('notif-drawer');
    await expect(drawer).toBeVisible();
    await expect(drawer.getByTestId('notif-item').first()).toBeVisible();

    const viewport = page.viewportSize();
    if (viewport && viewport.width <= 393) {
      const contentBox = await page.locator('.ant-drawer-content-wrapper').boundingBox();
      expect(contentBox).not.toBeNull();
      expect(Math.round(contentBox!.width)).toBeLessThanOrEqual(viewport.width);
      expect(Math.round(contentBox!.width)).toBeGreaterThanOrEqual(viewport.width - 2);
    }

    await expectNoHorizontalScroll(page);
  });
});
