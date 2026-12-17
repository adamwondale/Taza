# Frontend Guide (Refine + Ant Design)

## 1. Project layout

```
frontend/
  src/
    App.tsx                 <Refine> setup: dataProvider, authProvider, accessControlProvider, i18nProvider, resources, routes
    providers/
      dataProvider.ts       maps Refine CRUD to /api (list → { items, total }), custom actions via useCustomMutation
      authProvider.ts       login/logout/check/getIdentity using JWT (refresh token in httpOnly cookie)
      accessControl.ts      can({ resource, action }) answered from the user's permission list returned at login
      i18n.ts               react-i18next; locales/en.json, locales/am.json
    api/                    generated OpenAPI client (do not edit by hand)
    components/
      ResponsiveList.tsx    table on ≥ md, card list on < md (mandatory for every list page)
      MobileActionBar.tsx   sticky bottom bar for the primary action on < md
      DualDate.tsx          renders a date in Ethiopian and Gregorian per user preference
      Money.tsx             ETB formatting; renders nothing if the field is absent
      StatusBadge.tsx       order status → coloured tag + translated label
      AllowedActions.tsx    renders buttons for order.allowedActions, and order.blockedActions as disabled buttons with the translated reason
    pages/<resource>/       list.tsx, create.tsx, edit.tsx, show.tsx per resource
    pages/floor/            mobile-first floor screens (tickets, output entry)
    lib/ethiopianCalendar.ts  pure conversion functions (Vitest-tested)
    lib/format.ts           money/quantity formatting (Vitest-tested)
  e2e/                      Playwright (see 04-test-strategy.md)
```

## 2. Rules

1. **No business rules in the UI.** Buttons for state changes come only from `order.allowedActions`; disabled buttons and their reasons come only from `order.blockedActions` (`errors.<code>`). The UI never works out on its own why an action is unavailable. Validation in forms is for convenience; the API re-validates.
2. **All user-facing text through i18n keys.** Key format `area.element` (`orders.create.title`). Every key exists in both `en.json` and `am.json`; a Vitest test (VT-01-03) fails if a key is missing in either.
3. **Money only through `<Money>`**, which renders nothing when the API omitted the field (redacted for the role).
4. **Dates only through `<DualDate>`.** Primary calendar per user preference, the other in smaller text.
5. **Selectors for tests:** every interactive element in a phase's test list gets the `data-testid` named in that phase file. Prefer accessible roles and labels too.
6. **Errors:** API `ProblemDetails.code` maps to a translated message key `errors.<CODE>` shown with `notification.error`. Unknown codes show `errors.UNKNOWN`.

## 3. Responsive and mobile rules (mandatory)

Breakpoints are Ant Design's: `xs <576`, `sm ≥576`, `md ≥768`, `lg ≥992`, `xl ≥1200`.

| Rule | Detail |
|---|---|
| No horizontal page scroll | At 360 px width and up, `document.documentElement.scrollWidth ≤ window.innerWidth` on every page. Wide tables scroll inside their own container only on ≥ md |
| Lists | `<ResponsiveList>`: AntD `Table` on ≥ md, stacked cards (`List` + `Card`) on < md. Cards show the 3–4 key fields and a chevron to the detail page |
| Navigation | AntD `Sider` on ≥ lg; on < lg a top header with a hamburger opening a `Drawer` menu (`data-testid="nav-menu-button"`) |
| Forms | Single column on < md, two columns on ≥ lg. Labels above inputs on < md |
| Primary actions | On < md, the page's primary action sits in `<MobileActionBar>` fixed at the bottom; it must not cover content (add bottom padding) |
| Touch targets | Primary and destructive buttons ≥ 44 × 44 px on < md (AntD `size="large"`) |
| Text | Base font 14 px minimum; Ethiopic font `Noto Sans Ethiopic` loaded for Amharic |
| Modals | On < md, use full-width `Drawer` from the bottom instead of centred `Modal` for forms |
| Images | Proof and sample previews scale to container width; tap to open full screen |
| Floor screens | Designed for 360 × 640 first: one ticket per card, large status buttons, numeric keypad for counts (`inputMode="numeric"`) |

## 4. Data and real time

- Lists use Refine `useTable` (AntD integration) with server-side paging, sorting and filters.
- Forms use Refine `useForm` / `useModalForm` / `useDrawerForm`.
- Order actions: `useCustomMutation` → `POST /api/orders/{id}/actions/{action}`; on success invalidate the order and the list.
- SignalR (P11): one connection after login; incoming events call Refine `invalidate` and show an in-app notification.

## 5. PWA

`vite-plugin-pwa` with a manifest (name "Taza", icons generated from `assets/brand/taza-mark.png`, `theme_color` `#191D23`, `background_color` `#DEDCDC`). Cache the app shell only; never cache API responses containing prices. Introduced in P13; P00 only reserves the config.

## 6. Branding

The Taza palette is defined once in `frontend/src/theme.ts` (Ant Design `ConfigProvider` tokens and component overrides), using the colour roles and contrast rules in [05-ui-screens.md §1](05-ui-screens.md#1-palette-and-roles): primary `#191D23`, accent `#57707A`, secondary `#7B919C`, surface `#989DAA`, muted `#C5BAC4`, background `#DEDCDC`, cards white, plus success `#4F7A5F`, warning `#A8803A`, danger `#A6474A`.

- Change colours only in `theme.ts`. Components use theme tokens or the CSS that already exists in `index.css`; no new hard-coded hex values in components.
- White text is never placed on `#7B919C` (contrast too low); use `#191D23` text there.
- Logos are transparent PNGs in `frontend/public/`: `taza-logo.png` (full logo, login page), `taza-mark.png` / `taza-mark-white.png` (circle mark for light and dark backgrounds: mobile header and dark sidebar). Originals are in `assets/brand/`.
- The desktop sidebar is dark (`#191D23`), collapsible to icons, and remembers its state (`localStorage` key `taza_sider_collapsed`).
