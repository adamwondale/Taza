# UI Screens and Design Tokens (for Google Stitch)

Screen inventory for the Taza MVP, with the colour palette mapped to UI roles. Use the **master style prompt** once at the start of a Stitch project, then generate screens with the per-screen prompts. Generate the desktop version and the mobile version (360–393 px wide) of every screen marked **D+M**.

## 1. Palette and roles

| Token | Hex | Use |
|---|---|---|
| `primary` | `#191D23` | Main text, sidebar background, primary buttons, headings |
| `accent` | `#57707A` | Active nav item, links on dark, focus rings, selected tabs, "in progress" status, secondary filled buttons (white text) |
| `secondary` | `#7B919C` | Chips, progress bars, icons, borders on hover. **Dark text only** on this colour |
| `surface` | `#989DAA` | Dividers, disabled controls, table header lines, placeholder icons |
| `muted` | `#C5BAC4` | Subtle highlights: selected table row, "on hold" badge background, info banners |
| `background` | `#DEDCDC` | App background. Cards and inputs sit on white `#FFFFFF` |
| `card` | `#FFFFFF` | Cards, tables, drawers, inputs |

### Contrast rules (WCAG AA)

| Combination | Ratio (approx.) | Allowed for |
|---|---|---|
| `#191D23` on `#DEDCDC` or white | > 12:1 | All text |
| White on `#57707A` | ≈ 5.2:1 | Button labels, badges, body text |
| White on `#7B919C` | ≈ 3.3:1 | **Not for text.** Use `#191D23` text instead (≈ 5:1) |
| `#57707A` on `#DEDCDC` | ≈ 3.9:1 | Icons and large text only, not body links |
| `#191D23` on `#C5BAC4` | > 8:1 | All text |

### Semantic colours (added; the palette has no red/green)

Muted to sit with the palette. Use only for status, never decoration.

| Token | Hex | Use |
|---|---|---|
| `success` | `#4F7A5F` | Approved, paid, ready, delivered |
| `warning` | `#A8803A` | Awaiting client, low stock, due soon |
| `danger` | `#A6474A` | Cancelled, out of stock, overdue, bounced cheque, errors |
| `info` | `#57707A` | Same as accent |

### Order status badge colours

| Group | Statuses | Badge |
|---|---|---|
| New | Pending review | `surface` bg, `primary` text |
| Working | Design in progress, Proof uploaded, Sample in production, Mass production active | `accent` bg, white text |
| Waiting on client | Awaiting design approval, Awaiting sample approval | `warning` bg, white text |
| Approved / ready | Design approved, Sample ready, Sample approved, Production completed, Ready for delivery | `success` bg, white text |
| Closed | Delivered and closed | `primary` bg, white text |
| Paused | On hold | `muted` bg, `primary` text |
| Stopped | Cancelled | `danger` bg, white text |

### Type and shape

- Font: **Noto Sans** + **Noto Sans Ethiopic** (Amharic). Base 14 px, headings 20/24/30 px semibold.
- Radius: 8 px on cards, inputs and buttons; pill (999 px) for badges and the palette-style chips.
- Spacing scale 4/8/12/16/24/32. Card padding 16 (mobile) / 24 (desktop).
- Touch targets ≥ 44 px on mobile. Icons: outline style (Ant Design icons).
- Logo: black Taza mark (circle with "ታዛ") top-left of the sidebar and centred on login.

## 2. Master style prompt for Stitch

> Design a clean, calm business web app called **Taza** for a printing and garment production company in Ethiopia. Built with Ant Design components. Colour palette: primary #191D23 (dark sidebar, headings, primary buttons), accent #57707A (active states, selected tabs, in-progress badges), secondary #7B919C (chips, progress bars), surface #989DAA (dividers, disabled), muted #C5BAC4 (subtle highlights), background #DEDCDC with white cards. Status colours: success #4F7A5F, warning #A8803A, danger #A6474A. Font Noto Sans with Amharic (Noto Sans Ethiopic) support; labels may appear in Amharic. 8 px rounded corners, pill-shaped status badges, generous whitespace, soft shadows only on cards. Desktop: dark left sidebar with logo and navigation. Mobile (360–393 px): top bar with hamburger menu, one-column layout, cards instead of tables, sticky bottom action button. Currency ETB. Every date shows the Ethiopian date with the Gregorian date in smaller text beneath.

## 3. Screen inventory

**Legend:** D = desktop, M = mobile, D+M = both. Phase = build phase in `docs/phases/`. Roles: FM First Manager, SM Second Manager, DES Designer, ACC Accountant, PL/PO Print Lead/Operator, GL/GO Garment Lead/Operator.

### A. Access and shell

| # | Screen | Device | Roles | Phase | Key content |
|---|---|---|---|---|---|
| A1 | Login | D+M | All | P01 | Centred logo, username, password, "remember this device", language toggle አማ/EN, error message area |
| A2 | App shell (desktop) | D | All | P00 | Dark sidebar (logo, nav by role), top bar: search, notification bell with count, language switch, user menu |
| A3 | App shell (mobile) | M | All | P00 | Top bar: hamburger, page title, bell; slide-in drawer menu |
| A4 | Profile and settings | D+M | All | P01/P11 | Name, language, primary calendar, Telegram link card (QR on desktop, button on mobile), notification mute toggles (critical ones locked) |
| A5 | Notifications drawer | D+M | All | P11 | List grouped Today/Earlier, unread dot, "Mark all read", tap opens record |

### B. Dashboards

| #   | Screen               | Device          | Roles          | Phase | Key content                                                                                                                                                |
| --- | -------------------- | --------------- | -------------- | ----- | ---------------------------------------------------------------------------------------------------------------------------------------------------------- |
| B1  | Manager dashboard    | D+M             | SM, FM         | P12   | KPI cards: orders by status, overdue, awaiting client decision, ready to authorize (SM), ready for delivery, stock alerts, receivables total; overdue list |
| B2  | Accountant dashboard | D+M             | ACC            | P12   | Ready to invoice (production completed), cheques to deposit/clear, overdue credit, payments today                                                          |
| B3  | Designer dashboard   | D+M             | DES            | P12   | My queue count, revision requests with client notes, deadlines this week                                                                                   |
| B4  | Floor home           | M (D secondary) | PL, PO, GL, GO | P12   | Today's tickets for my floor, paused tickets, store stock alerts, big "Open queue" button                                                                  |

### C. Clients

| # | Screen | Device | Roles | Phase | Key content |
|---|---|---|---|---|---|
| C1 | Clients list | D+M | FM, SM, ACC | P02 | Search (name/phone/TIN), type filter; table on desktop, cards on mobile |
| C2 | Create / edit client | D+M | FM, SM, ACC | P02 | Drawer form: name, type, contact person, phones, Telegram/WhatsApp, email, address, TIN; duplicate-phone warning banner with "Save anyway" |
| C3 | Client detail | D+M | FM, SM, ACC | P02/P09 | Contact card, balance summary (billed/paid/outstanding), order history list |

### D. Orders (core)

| # | Screen | Device | Roles | Phase | Key content |
|---|---|---|---|---|---|
| D1 | Orders list | D+M | FM, SM, ACC | P03 | Filters (status, category, overdue), search, status badges, deadline dual-date, overdue tag; list/board toggle |
| D2 | Orders board | D+M | FM, SM | P03 | Kanban columns by status group (desktop); segmented status filter + cards (mobile) |
| D3 | Create order | D+M | FM, SM | P03 | Sections: client, title, specs, deadline, priority, sample required, order lines editor (each line: kind Print/Garment/Service, description, quantity/unit, unit price, size breakdown grid on garment lines; add/remove line) with totals, category shown as a read-only chip (Printing/Garment/Mixed), payment terms, deposit %, deposit gate, attachments; sticky save bar on mobile |
| D4 | Order detail – overview | D+M | All (prices hidden for DES/floor) | P03 | Header: order number, client, status badge, deadline, overdue tag; **progress stepper** (Intake → Design → Sample → Production → Payment → Delivery); allowed-action buttons plus blocked actions shown disabled with the reason underneath (e.g. "Deposit not received"); key facts |
| D5 | Order detail – Design tab | D+M | FM, SM, DES | P04 | Proof gallery with versions (v1, v2…), approved tag, download, upload (designer), share log, decision history, revision count |
| D6 | Order detail – Materials tab | D+M | SM (edit), FM (view) | P06 | Material status chip, lines with source (Taza/Client), stage, reserved/needed progress bars, client material receipts |
| D7 | Order detail – Production tab | D+M | FM, SM, leads | P07/P08 | One sample ticket card and one mass ticket per production line, each tagged with its floor (photos, status, good/waste, per-size grid), planned vs actual materials |
| D8 | Order detail – Billing tab | D+M | ACC, SM, FM (view) | P09 | Totals, balance, payment status badge, invoices list, payments list (method, reference, cheque status), pending cheques amount, cheque history (received → deposited → cleared/bounced, who and when), reverse action |
| D9 | Order detail – Delivery tab | D+M | FM, SM | P10 | Delivered vs ordered progress per production line, delivery records (lines and quantities) with receiver and photo, delivery note PDF button |
| D10 | Order detail – Timeline | D+M | All | P03 | Vertical timeline of status changes, decisions, files, stock movements, payments; who and when |

### E. Order dialogs (drawers on mobile)

| # | Screen | Device | Roles | Phase | Key content |
|---|---|---|---|---|---|
| E1 | Assign designer (start design) | D+M | SM | P04 | Designer picker, deposit-gate warning if blocked |
| E2 | Share proof | D+M | FM, SM | P04 | Proof preview, download button, channel choice (Telegram, WhatsApp, Flash drive, In person, Email) |
| E3 | Log client decision | D+M | FM, SM | P04/P07 | Approved / Changes requested / Rejected; client contact, notes, evidence upload; scope (sample vs design) for sample gate; outcome (hold/cancel) for rejected |
| E4 | Reason dialog | D+M | FM, SM | P03 | Hold / cancel / skip sample / close early: reason field, confirm (danger style for cancel) |
| E5 | Authorize mass production | D+M | SM | P08 | Checklist (sample approved ✓, materials ready ✓, deposit ✓/✗), stock to be deducted per item, confirm |
| E6 | Authorize credit | D+M | SM | P09 | Amount, due date (dual calendar), note |
| E7 | Record delivery | D+M | FM, SM | P10 | Quantity, receiver name/phone, date, photo of signed note |
| E8 | Record payment | D+M | ACC | P09 | Amount, method tabs (Cash / Bank transfer / Cheque), reference, bank, cheque number, receipt photo |
| E9 | Create invoice | D+M | ACC | P09 | Deposit/final, amount, VAT, withholding, fiscal receipt number |

### F. Design

| #   | Screen       | Device | Roles   | Phase | Key content                                                                                   |
| --- | ------------ | ------ | ------- | ----- | --------------------------------------------------------------------------------------------- |
| F1  | Design queue | D+M    | DES, SM | P04   | Tabs: Mine / Unassigned / All; cards with deadline, client, revision notes; self-assign       |
| F2  | Proof upload | D+M    | DES     | P04   | Drag-drop zone (desktop) / file-camera picker (mobile), file type/size hints, version preview |

### G. Floor (mobile-first)

| #   | Screen                     | Device | Roles          | Phase   | Key content                                                                                                         |
| --- | -------------------------- | ------ | -------------- | ------- | ------------------------------------------------------------------------------------------------------------------- |
| G1  | Floor queue                | M      | PL, PO, GL, GO | P07     | Ticket cards: order number, client, Sample/Mass tag, deadline, status; filter chips Queued / In progress / Paused   |
| G2  | Ticket detail              | M      | Floor          | P07/P08 | Approved proof image, specs, quantity, materials list, assignees; big buttons Start / Pause / Mark ready / Complete |
| G3  | Assign workers             | M      | PL, GL         | P07     | Checklist of floor staff, save                                                                                      |
| G4  | Pause reason sheet         | M      | Floor          | P07     | Bottom sheet: Machine breakdown, Material missing, Power cut, Other + note                                          |
| G5  | Mark sample ready (camera) | M      | Floor          | P07     | Camera/photo picker, thumbnails, confirm                                                                            |
| G6  | Log output                 | M      | Floor          | P08     | Large numeric inputs: good, waste; per-size grid for garments; progress ring to target                              |
| G7  | Complete production        | M      | PL, GL, SM     | P08     | Final count, extra material used, unused returned, override reason (SM, below target)                               |

### H. Inventory

| # | Screen | Device | Roles | Phase | Key content |
|---|---|---|---|---|---|
| H1 | Stock balances | D+M | SM, FM, leads | P05 | Store switch (2nd / 6th floor), on hand / reserved / available, state badge (OK / Low / Out), filter by state |
| H2 | Item catalog | D+M | SM | P02 | Code, Amharic/English name, category, unit, reorder levels |
| H3 | Create / edit item | D+M | SM | P02 | Fields + reorder level per store |
| H4 | Item detail / movement history | D+M | SM, leads | P05 | Balance per store, movement ledger (type, qty ±, order link, user, date) |
| H5 | Stock in | D+M | SM, leads | P05 | Item, store, quantity, unit cost, supplier, reference, date |
| H6 | Damage request | M (D) | Leads | P05 | Item, quantity, reason, photo (camera) |
| H7 | Damage approvals | D+M | SM | P05 | Pending requests with photo, approve / reject |
| H8 | Transfer + receive | D+M | SM, leads | P05 | From/to store, quantity; incoming transfers list with "Confirm received" |
| H9 | Stock count | D+M | SM | P05 | Store, item rows with system qty and counted qty input, variance summary |
| H10 | Suppliers | D+M | SM | P02 | List + create drawer |

### I. Finance

| # | Screen | Device | Roles | Phase | Key content |
|---|---|---|---|---|---|
| I1 | Receivables | D+M | ACC, SM, FM | P09 | Credit orders: client, balance, due date, Overdue badge, ageing buckets summary |
| I2 | Cheques | D+M | ACC | P09 | Cheques by status (Received / Deposited / Cleared / Bounced) with quick status actions |

### J. Reports and documents

| # | Screen | Device | Roles | Phase | Key content |
|---|---|---|---|---|---|
| J1 | Reports hub | D+M | Per role | P12 | Report cards grouped Orders / Sales / Finance / Stock / Production; money reports hidden for non-finance |
| J2 | Report view | D+M | Per role | P12 | Date range filter (drawer on mobile), table/cards, totals row, Export Excel / PDF |
| J3 | Quotation (PDF layout) | Print A4 | — | P12 | Logo, company details, client, order number, both dates, lines, totals, terms, signature |
| J4 | Delivery note (PDF layout) | Print A4 | — | P12 | Logo, order, items, quantity delivered, receiver name, signature boxes |

### K. Administration

| # | Screen | Device | Roles | Phase | Key content |
|---|---|---|---|---|---|
| K1 | Users list | D+M | SM, Admin | P01 | Name, role, floor, active status, Telegram linked icon |
| K2 | Create / edit user | D+M | SM, Admin | P01 | Name, phone, username, role, floor, password / reset, deactivate |
| K3 | Audit log | D | SM | P12 | Filters (entity, user, date), table with old → new values |
| K4 | Data import | D | SM | P13 | Upload clients / opening stock Excel, dry-run results with row errors, import button |

### L. System states

| # | Screen | Device | Phase | Key content |
|---|---|---|---|---|
| L1 | Empty states | D+M | P02+ | Illustration-free: icon, one line, primary action (e.g. "No orders yet – Create order") |
| L2 | Forbidden (403) | D+M | P01 | "You don't have access to this page", back to dashboard |
| L3 | Not found (404) | D+M | P00 | Simple message and home link |
| L4 | Offline | M | P13 | "No connection" shell page (PWA) |
| L5 | Loading skeletons | D+M | P00 | Skeletons for list, card and detail pages |
| L6 | Error toast / banner | D+M | P00 | Translated API error message pattern |

## 4. Generation order (most value first)

1. A1 Login, A2/A3 shell → sets the visual language
2. D4 Order detail overview (with stepper and actions) → the most-used screen
3. D1 Orders list + D3 Create order
4. G1 Floor queue, G2 Ticket detail, G6 Log output (mobile)
5. B1 Manager dashboard
6. D5 Design tab, E3 Client decision, F1 Design queue
7. H1 Stock balances, D6 Materials tab, E5 Authorize mass production
8. D8 Billing tab, E8 Record payment, I1 Receivables
9. Remaining screens and system states

## 5. Per-screen prompt template

> Using the Taza style above, design the **[screen name]** screen for **[desktop 1440 px / mobile 390 px]**. User: **[role]**. It shows: **[key content from the table]**. Primary action: **[button]**. Use [table / cards], status badges in the defined colours, ETB amounts right-aligned, dates in Ethiopian with Gregorian below. Keep it uncluttered.

Example:

> Using the Taza style above, design the **Order detail – overview** screen for **mobile 390 px**. User: **Second Manager**. It shows: order number TZ-2026-00042, client "Abebe Trading", category Printing, status badge "Sample approved" (success colour), deadline ኅዳር 25, 2019 / 4 Dec 2026, a horizontal progress stepper (Intake, Design, Sample, Production, Payment, Delivery) with Sample complete, tabs Overview / Design / Materials / Production / Billing / Delivery / Timeline, key facts (quantity 1,000 sheets, total 12,500.00 ETB, material status Ready). Primary action: sticky bottom button "Authorize mass production" in primary #191D23. Secondary action "Put on hold" as outline button.
