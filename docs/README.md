# Taza – Build Plan

This folder is the build plan for the Taza Order, Production and Inventory Management System. It turns the SRS (v0.1) into small, test-proven phases that a developer or an AI model can execute one at a time.

## How to read this folder

| File | Purpose | Read when |
|---|---|---|
| [00-master-plan.md](00-master-plan.md) | Product summary, scope, stack, phase roadmap. Also the input for `/gsd-new-project --auto` | First, once |
| [01-conventions-and-tdd.md](01-conventions-and-tdd.md) | The TDD protocol, naming, commits, what "done" means | Before every phase |
| [02-backend-guide.md](02-backend-guide.md) | ASP.NET Core architecture, domain model, state machine, error codes, API rules | Before any backend task |
| [03-frontend-guide.md](03-frontend-guide.md) | Refine + Ant Design structure, responsive/mobile rules, i18n, selectors | Before any frontend task |
| [04-test-strategy.md](04-test-strategy.md) | Test layers, viewports, seed data, helpers, how to run a phase gate | Before writing tests |
| [05-ui-screens.md](05-ui-screens.md) | Colour tokens, Stitch prompts, full screen inventory | Before designing or building any screen |
| [phases/](phases/) | One file per phase: scope, tasks, exact tests, exit gate | The phase you are working on |

## Phase list

| Phase | Name | Proves |
|---|---|---|
| [P00](phases/P00-walking-skeleton.md) | Walking skeleton | Solution, tooling, CI, test harness on 4 viewports |
| [P01](phases/P01-auth-roles-i18n.md) | Auth, roles, language, calendar | Login, permissions, Amharic/English, Ethiopian dates |
| [P02](phases/P02-master-data.md) | Clients, items, stores | Master data screens |
| [P03](phases/P03-orders-intake.md) | Order intake and state machine core | Create orders, quotation, list, hold/resume/cancel |
| [P04](phases/P04-design-and-gate1.md) | Design and client design approval | Proofs, versions, design gate |
| [P05](phases/P05-inventory.md) | Inventory | Stock ledger, stock in, damage, transfer, count, alerts |
| [P06](phases/P06-materials-allocation.md) | Materials and stock allocation | Reservation, shortage, client material |
| [P07](phases/P07-samples-and-gate2.md) | Samples and client sample approval | Floor routing, mobile tickets, sample gate |
| [P08](phases/P08-mass-production.md) | Mass production | Authorization, stock issue, output counts, completion |
| [P09](phases/P09-billing-payments.md) | Billing and payments | Invoices, payments, cheques, credit, deposit gate |
| [P10](phases/P10-delivery-closure.md) | Delivery and closure | Delivery, partial delivery, cancellation effects |
| [P11](phases/P11-notifications.md) | Notifications | In-app real-time, Telegram, reminders |
| [P12](phases/P12-dashboards-reports-audit.md) | Dashboards, reports, documents, audit | Role dashboards, exports, PDFs, audit log |
| [P13](phases/P13-hardening-golive.md) | Hardening and go-live | Full acceptance suite, import, backup, PWA, security |

## Golden rules

1. **Test first.** Write the tests listed in the phase file, watch them fail, then write code until they pass.
2. **One phase at a time.** A phase is done only when its tests and every earlier phase's tests pass on all viewports.
3. **The API owns every business rule.** The frontend displays data and calls the API. Nothing more.
4. **Do not change a listed test to make it pass.** If a test looks wrong, stop and raise it.

## Using with GSD Core

GSD Core is installed globally. To drive this plan with GSD:

```
/gsd-new-project --auto @docs/00-master-plan.md
```

Then for each phase: `/gsd-discuss-phase N` (or `--auto`), `/gsd-plan-phase N`, `/gsd-execute-phase N`, `/gsd-verify-work N`. Point the planner at the matching `docs/phases/Pxx-*.md` file; its test lists are the phase's acceptance criteria.
