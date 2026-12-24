# Taza Floor Manual (English)

For **2nd Floor (Printing)** and **6th Floor (Garment)** leads and operators.

## Key Routes

- `/floor` — Active sample and mass production tickets assigned to your floor.
- `/stock` — Read-only balance check and material shortage visibility.
- `/orders/:id` — Production specifications, approved proofs, and output logging (no prices visible).
- `/profile` — Language (`en`/`am`), calendar (`GC`/`EC`), and Telegram alert pairing.

## Daily Floor Workflow

1. **Sample Tickets** — Start only after design approval is confirmed on the order. Upload sample photos when ready.
2. **Mass Production Tickets** — Start only after manager authorization and material allocation.
3. **Output Reporting** — Record produced quantities and any damaged units directly on `/floor`. Totals update progress toward the target automatically.
4. **Client Material Receipts** — Confirm receipt of client-supplied materials without altering Taza warehouse stock.
5. **No Prices Visible** — Floor accounts never see prices, discounts, invoices, or payment totals.

## Installing Taza on Your Phone (PWA)

1. Open Taza in Chrome (Android) or Safari (iOS) while connected to the shop network.
2. Tap the browser menu and choose **Add to Home screen** / **Install app**.
3. Taza never stores live API or order data offline — if the connection drops, you will see **No connection**. Reconnect and tap **Try again**.
