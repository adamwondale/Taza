# Taza

Order, production and inventory management system for **Taza Printing and Advertising**.

Taza runs printing, garment production, material sales, tenders and advertising. This system tracks every printing and garment job from the moment a client places it until it is delivered and paid. It covers design approval, sample production, mass production, stock and payments.

> **Status:** P01 adds sign-in, role-based access, user administration, and English and Amharic preferences. [Roadmap and test cases](docs/README.md)

## Run Taza locally

With Docker Compose running, start the development stack and open `http://localhost:8080`. Enable demo accounts on a development database to sign in as `sm` with password `Test@12345`.

```powershell
$env:TAZA_SEED_DEMO_USERS = 'true'
docker compose up -d --build --wait
```

Production requires a private `Jwt__SigningKey` of at least 32 bytes and an HTTPS entry point. Development and Testing generate a temporary signing key when the setting is absent.

For phase verification, install the frontend dependencies and Chromium, then run the gate. The development and test stacks both use port 8080.

```powershell
docker compose down
npm --prefix frontend ci
npm --prefix frontend exec -- playwright install chromium
./scripts/verify-phase.ps1 -Phase P01
docker compose -f docker-compose.test.yml down -v
```

---

## What the system does (MVP)

| Area | What it covers |
|---|---|
| **Orders** | Client records, job intake (Printing or Garment), specifications, quotation, deadlines, payment terms |
| **Design** | Design queue, proof upload with versioning, client design approval |
| **Samples** | Sample tickets routed to the right floor, client sample approval |
| **Production** | Mass production authorized by the Second Manager, floor progress and output counts, completion alerts |
| **Inventory** | Stock per floor store: stock in, reservation, issue, return, damage, transfer, count, low/out-of-stock alerts. Taza stock is deducted automatically; client-supplied material is recorded only |
| **Finance** | Invoices, payments (cash, bank transfer, cheque), deposits, credit authorization, receivables |
| **Delivery** | Delivery records, partial delivery, order closure |
| **Notifications** | In-app (real time) and Telegram bot |
| **Reports** | Dashboards per role; orders, sales, payments, receivables ageing, stock and usage reports (Excel/PDF) |
| **Audit** | Full change history for every record |

The interface is in **Amharic and English**, with **Ethiopian and Gregorian** dates. Floor staff use it on their phones.

## Order workflow

Each order moves through fixed states. The system blocks a step until its conditions are met.

```
PENDING_REVIEW
  -> DESIGN_IN_PROGRESS -> PROOF_UPLOADED -> AWAITING_DESIGN_APPROVAL -> DESIGN_APPROVED
  -> SAMPLE_IN_PRODUCTION -> SAMPLE_READY -> AWAITING_SAMPLE_APPROVAL -> SAMPLE_APPROVED
  -> MASS_PRODUCTION_ACTIVE -> PRODUCTION_COMPLETED
  -> READY_FOR_DELIVERY -> DELIVERED_AND_CLOSED

Any active state -> ON_HOLD (resumes where it left off) or CANCELLED
```

Key rules:

- **Two client gates.** Design and sample approval must be logged before work continues. "Changes requested" loops back; "rejected" puts the order on hold or cancels it.
- **Floor routing.** Printing jobs go to the 2nd floor; garment jobs go to the 6th floor.
- **Material check.** Mass production cannot start until Taza stock is reserved or client material is received.
- **Authorization.** Only the Second Manager starts mass production. Reserved Taza stock is deducted at that moment.
- **Payment.** Delivery requires full payment or credit approved by the Second Manager. Deposit timing is set per order.

## User roles

| Role | Main tasks |
|---|---|
| First Manager | Client intake, quotations, sharing proofs and samples, logging client decisions, delivery |
| Second Manager | Order review, materials, production authorization, credit, stock approvals, reports, admin |
| Designer | Design queue and proof uploads |
| Accountant | Invoices, payments, receivables |
| Print lead / operators (2nd floor) | Printing tickets, output counts, 2nd-floor store |
| Garment lead / operators (6th floor) | Garment tickets, output counts, 6th-floor store |

Floor staff and designers never see prices or payments.

## Tech stack

| Layer | Technology |
|---|---|
| Backend API | ASP.NET Core Web API, .NET 10, C# (Clean Architecture) |
| Database | PostgreSQL with Entity Framework Core |
| Auth | ASP.NET Core Identity, JWT, policy-based permissions |
| Background jobs | Hangfire |
| Real time | SignalR |
| Notifications | Telegram Bot API |
| File storage | S3-compatible object storage |
| Reports | ClosedXML (Excel), QuestPDF (PDF) |
| Frontend | Refine (React + Vite), TypeScript, Ant Design, react-i18next (Amharic/English), PWA |
| Testing | xUnit, Testcontainers, Playwright |
| Hosting | Docker Compose (nginx serving the frontend, api, postgres) |

**Rule:** all business logic lives in the C# API. The React frontend only displays data and calls the API.

## Planned repository layout

```
/backend
  Taza.Domain           entities, order state machine, business rules
  Taza.Application      use cases, validation
  Taza.Infrastructure   EF Core, storage, Telegram, jobs
  Taza.Api              REST endpoints, auth, SignalR hubs
  Taza.Tests
/frontend               Refine + Ant Design app (Vite)
/docs                   architecture notes, API contract
docker-compose.yml
```

## Roadmap

| Release | Scope |
|---|---|
| **R1 – MVP core** | Orders, workflow and gates, production tickets, inventory, payments, delivery, in-app notifications, dashboards |
| **R1.1** | Telegram notifications, reports and exports, quotation and delivery-note PDFs |
| **R2** | Direct sale of printing materials, purchase orders, supplier payables |
| **R3** | Tenders, advertising, and new business lines (newspaper printing, EGP, event planning, interior design) |

## Getting started

Setup instructions will be added when development starts.
