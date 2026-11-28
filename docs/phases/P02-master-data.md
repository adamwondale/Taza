# P02 – Master Data: Clients, Items, Stores

**Goal:** maintain clients and the inventory item catalog with per-store reorder levels.

**SRS refs:** FR-CLI-01..03, FR-INV-01, FR-INV-10. **Depends on:** P01. **Out of scope:** client statement balances (filled in P09), stock movements (P05), credit limit (later release).

## Tasks

| ID | Task | Detail |
|---|---|---|
| T02-01 | Client entity + API | `GET/POST/PATCH /api/clients`, search `q` over name/phone/TIN. Permissions: create/edit FM, SM, Accountant; view all office roles |
| T02-02 | Duplicate warning | `POST /api/clients/check-duplicate {phones[], tin}` → `{duplicates:[{id,name,matchedOn}]}`; create still allowed (warning only) |
| T02-03 | Client page | `GET /api/clients/{id}` with orders list (empty until P03) |
| T02-04 | Locations | Seed `STORE_2F` (2nd floor), `STORE_6F` (6th floor) |
| T02-05 | Item catalog API | `GET/POST/PATCH /api/items`; fields code (unique, upper-case), nameEn, nameAm, category, unit, standardCost, active; `PUT /api/items/{id}/locations` sets reorder level per store |
| T02-06 | Suppliers | `GET/POST /api/suppliers` (name, phone, itemsNote) |
| T02-07 | Seed scenarios | `client-basic`, `items-basic` |
| T02-08 | UI | Clients list/create/edit/show; Items list/create/edit with store reorder levels; Suppliers list/create. All lists via `ResponsiveList` |

## Backend unit tests (`[Trait("Phase","P02")]`)

| ID | Class | Method | Given / When / Then |
|---|---|---|---|
| UT-02-01 | `CreateClientValidatorTests` | `Name_Empty_Fails` | name "" → `VALIDATION_FAILED` on `name` |
| UT-02-02 | `CreateClientValidatorTests` | `Phone_InvalidEthiopianFormat_Fails` | "12345" → fails; accepted formats `09xxxxxxxx`, `07xxxxxxxx`, `+2519xxxxxxxx`, `+2517xxxxxxxx` |
| UT-02-03 | `CreateClientValidatorTests` | `Phone_ValidFormats_Pass` | each accepted format passes |
| UT-02-04 | `PhoneNormalizerTests` | `Normalize_LocalAndInternational_ReturnSameValue` | `0911000001` and `+251911000001` normalize to `+251911000001` |
| UT-02-05 | `DuplicateClientCheckerTests` | `Check_SamePhoneDifferentFormat_ReportsDuplicate` | existing `0911000001`; check `+251911000001` → one duplicate, matchedOn `phone` |
| UT-02-06 | `DuplicateClientCheckerTests` | `Check_SameTin_ReportsDuplicate` | matchedOn `tin` |
| UT-02-07 | `CreateItemValidatorTests` | `Code_Lowercase_IsUppercasedAndAccepted` | `paper-a4` stored as `PAPER-A4` |
| UT-02-08 | `CreateItemValidatorTests` | `Code_Duplicate_Fails` | existing code → `VALIDATION_FAILED` on `code` |
| UT-02-09 | `CreateItemValidatorTests` | `ReorderLevel_Negative_Fails` | −1 → fails |
| UT-02-10 | `CreateItemValidatorTests` | `NameAm_Required` | missing Amharic name → fails |

## E2E tests (`e2e/tests/p02-master-data.spec.ts`)

| ID | Title | Steps | Expected | Tags |
|---|---|---|---|---|
| E2E-02-01 | `manager creates a client` | login fm; Clients → `clients-create`; name, type Company, phone `0911222333`; save | redirected to client show; name visible; list contains it | `@P02` |
| E2E-02-02 | `duplicate phone shows warning but allows save` | seed client-basic; fm creates client with phone `+251911000001` | `client-duplicate-warning` lists "Abebe Printing Buyer"; tap `client-save-anyway` → saved | `@P02` |
| E2E-02-03 | `invalid phone blocks save with field error` | phone `12345` | field error under phone; no request succeeds | `@P02` |
| E2E-02-04 | `client search finds by phone` | seed client-basic; type `0911000001` in `clients-search` | one result | `@P02` |
| E2E-02-05 | `designer cannot create clients` | `apiAs(designer1)` POST /api/clients | 403 `AUTH_FORBIDDEN` | `@P02 @api` |
| E2E-02-06 | `second manager creates item with store reorder level` | sm; Items → create `PAPER-A3`, names en/am, unit sheet; reorder STORE_2F 100 | show page lists STORE_2F reorder 100 | `@P02` |
| E2E-02-07 | `item list shows cards on small screens` | seed items-basic; open items on small | `item-card` ×2; no horizontal scroll | `@P02` |
| E2E-02-08 | `duplicate item code rejected` | create item `PAPER-A4-80` again | field error on code | `@P02` |
| E2E-02-09 | `supplier created and listed` | sm creates supplier "Addis Paper" | appears in list | `@P02` |

**data-testid:** `clients-create`, `clients-search`, `client-card`, `client-duplicate-warning`, `client-save-anyway`, `items-create`, `item-card`, `item-reorder-<locationCode>`, `suppliers-create`.

## Exit checklist

- [ ] All UT-02, E2E-02 pass on 4 viewports + full regression
- [ ] Amharic labels present for all new fields

## Open questions

_(none yet)_
