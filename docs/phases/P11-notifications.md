# P11 – Notifications: In-App Real Time, Telegram, Reminders

**Goal:** every event in the SRS notification matrix reaches the right people in the app instantly and on Telegram; scheduled reminders run for deadlines, pending client decisions and overdue credit.

**SRS refs:** FR-NOT-01..04, FR-USR-05, FR-APR-06, FR-PAY-07, FR-ORD-06, §5.11 event matrix, AT-14. **Depends on:** P10. **Out of scope:** SMS, email.

## Tasks

| ID | Task | Detail |
|---|---|---|
| T11-01 | Outbox | Domain events write `NotificationOutbox` rows in the same transaction; a Hangfire job delivers them (in-app record + SignalR push + Telegram) with retry |
| T11-02 | Recipient rules | `NotificationRecipientResolver`: event → roles/users per matrix below |
| T11-03 | SignalR | Hub `/hubs/notifications`, user-scoped groups; client invalidates Refine queries and shows toast |
| T11-04 | Telegram link | `POST /api/me/telegram-link` → one-time deep link `https://t.me/<bot>?start=<token>` (valid 15 min); webhook `/api/telegram/webhook` stores chat id on `/start <token>`; `DELETE /api/me/telegram-link` unlinks |
| T11-05 | Message templates | Per event, in the user's language; floor roles and designers get no amounts; each message ends with a link to the record |
| T11-06 | Mute settings | `PATCH /api/me/notification-settings`; critical types cannot be muted: assignment, gate decision, production completed, out of stock |
| T11-07 | Reminders (Hangfire recurring, daily 08:00 EAT) | Deadline in 2 days and deadline passed (FM, SM, current assignee); no client decision 3 days after sharing (FM); credit overdue daily (Accountant) and weekly Monday summary (SM) |
| T11-08 | UI | Bell with unread count (`notif-bell`), notifications drawer, mark read/all read, Telegram link card in profile with QR on desktop, mute toggles |

### Event matrix

| Event | Recipients |
|---|---|
| Order created | SM |
| Designer assigned / design changes requested | Assigned designer |
| Proof uploaded | FM, SM |
| Client decision logged | SM; designer (design gate); floor lead (sample gate) |
| Ticket created / assigned | Floor lead; assigned workers |
| Sample ready | FM, SM |
| Sample approved (ready to authorize) | SM |
| Production completed | SM, FM, Accountant |
| Ready for delivery | FM |
| Low stock / out of stock / order shortage | SM, FM, store's floor lead |
| Damage request pending | SM |
| Deadline in 2 days / passed | FM, SM, current assignee |
| Payment received / cheque bounced | Accountant, SM |
| Credit overdue | Accountant (daily), SM (weekly) |

## Backend unit tests (`[Trait("Phase","P11")]`)

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-11-01 | `RecipientResolverTests` | `ProductionCompleted_ResolvesSmFmAccountant` | → exactly those 3 users |
| UT-11-02 | `RecipientResolverTests` | `LowStockAtStore2F_IncludesPrintLeadNotGarmentLead` | → SM, FM, printlead |
| UT-11-03 | `RecipientResolverTests` | `SampleDecision_IncludesFloorLeadOfOrderFloor` | Garment → garmentlead |
| UT-11-04 | `RecipientResolverTests` | `DesignDecision_IncludesAssignedDesigner` | → designer1 + SM |
| UT-11-05 | `TemplateTests` | `PaymentReceived_ForAccountant_ContainsAmount` | contains "25,000.00 ETB" |
| UT-11-06 | `TemplateTests` | `TicketAssigned_ForOperator_ContainsNoAmount` | no "ETB" substring |
| UT-11-07 | `TemplateTests` | `AmharicUser_GetsAmharicTemplate` | language am → Amharic text key used |
| UT-11-08 | `MuteTests` | `MutedNonCriticalType_NotDelivered` | order created muted → no delivery |
| UT-11-09 | `MuteTests` | `CriticalType_IgnoresMute` | production completed muted → delivered |
| UT-11-10 | `TelegramLinkTests` | `StartWithValidToken_StoresChatId` | → chat id saved, token consumed |
| UT-11-11 | `TelegramLinkTests` | `StartWithExpiredToken_Rejected` | FakeTime +16 min → not linked |
| UT-11-12 | `ReminderJobTests` | `DeadlineInTwoDays_NotifiesFmSmAssignee` | FakeTime; order deadline +2 days → 3 recipients |
| UT-11-13 | `ReminderJobTests` | `ClientDecisionPendingThreeDays_NotifiesFm` | shared 3 days ago, no decision → FM |
| UT-11-14 | `ReminderJobTests` | `ClientDecisionPendingTwoDays_NoReminder` | → none |
| UT-11-15 | `ReminderJobTests` | `OverdueCredit_DailyAccountant_WeeklySmOnMonday` | Monday → both; Tuesday → accountant only |
| UT-11-16 | `OutboxTests` | `TelegramFailure_RetriesAndKeepsInAppRecord` | fake sender throws once → in-app saved, Telegram retried |

## E2E tests (`e2e/tests/p11-notifications.spec.ts`)

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-11-01 | `real-time alert reaches supervisor without refresh` | sm logged in on dashboard (page A); in parallel printlead completes production (page B, P08 path) | page A `notif-bell` count increments within 5 s without reload; drawer shows "Production completed" | `@P11` |
| E2E-11-02 | `telegram message queued for linked users with right content` | link sm's Telegram via test webhook call with token; trigger production completed | `GET /api/test/outbox` has Telegram message to sm chat id with order number and link | `@P11 @api` |
| E2E-11-03 | `operator telegram message has no amounts` | link printop; assign ticket | outbox message for printop contains no "ETB" | `@P11 @api` |
| E2E-11-04 | `AT-14 low stock alert sent once` | stock at reorder+10; approve damage 15, then 5 more | outbox and in-app: exactly one Low-stock message per recipient | `@P11` |
| E2E-11-05 | `deadline reminder after clock moves` | order deadline D+2; setClock to 08:00 that day; trigger reminder job (`POST /api/test/jobs/reminders`) | fm, sm notified "due in 2 days" | `@P11` |
| E2E-11-06 | `client decision reminder after three days` | proof shared; setClock +3 days; run job | fm notified | `@P11` |
| E2E-11-07 | `muting non-critical but not critical types` | sm mutes "Order created" and tries to mute "Production completed" | first toggle saves; second disabled with tooltip | `@P11` |
| E2E-11-08 | `mark all read clears badge` | sm with 3 unread; `notif-mark-all` | badge hidden | `@P11` |
| E2E-11-09 | `telegram linking flow in profile` | fm profile → `telegram-link` shows link (QR on desktop only) | link matches `t.me/` pattern; QR hidden on small | `@P11` |
| E2E-11-10 | `notifications drawer fits phones` | small: open bell | full-width drawer, items wrap, no horizontal scroll | `@P11 @floor` |

Add `POST /api/test/jobs/{name}` (Testing only) to trigger Hangfire jobs synchronously.

**data-testid:** `notif-bell`, `notif-count`, `notif-drawer`, `notif-item`, `notif-mark-all`, `telegram-link`, `telegram-qr`, `mute-<type>`.

## Exit checklist

- [ ] All UT-11, E2E-11 pass on 4 viewports + full regression
- [ ] Telegram bot token only from environment/secret store; never committed

## Open questions

_(none yet)_
