# Conventions and TDD Protocol

Every person or model working on Taza follows this file. It is short on purpose. Read it before every phase.

## 1. The TDD loop (mandatory)

For each task in a phase file, in the order listed:

1. **Read** the task, its SRS references, and the tests attached to it.
2. **Write the tests first**, exactly as specified: file, class, method name, Given/When/Then, assertions. Use the names in the phase file verbatim.
3. **Run them and confirm they fail** for the expected reason (missing type, missing endpoint, wrong value). A test that passes before you write code is a bad test: fix the test setup, not the assertion.
4. **Write the minimum code** that makes those tests pass. Do not add behaviour no test asks for.
5. **Run the tests again** until they pass.
6. **Refactor** while keeping them green.
7. **Run the phase gate** (see §5). All earlier phases must still pass.
8. **Commit** (see §4).

### Hard rules

- **Never edit an assertion, expected value or test name to make a test pass.** If a listed test looks wrong or impossible, stop. Add the question to the `## Open questions` section at the bottom of the phase file and ask the owner.
- **Never skip, comment out or mark a test as `Skip` / `test.fixme`** to get a green run.
- **Never implement work from a later phase**, even if it looks easy. Later phases have their own tests.
- **Never put a business rule in the frontend.** If the UI needs to know whether an action is allowed, the API tells it (`allowedActions` on the order DTO).
- **Never edit or delete** a stock movement or payment row. Use reversal entries.
- If you add a test the phase file does not list (allowed, encouraged for edge cases), name it with the same convention and the same phase tag.

## 2. Naming

| Thing | Convention | Example |
|---|---|---|
| C# backend unit test class | `<UnitUnderTest>Tests` | `OrderStateMachineTests` |
| C# test method | `Method_Scenario_ExpectedResult` | `StartDesign_FromPendingReview_MovesToDesignInProgress` |
| xUnit phase tag | `[Trait("Phase", "P03")]` on the class | |
| Playwright spec file | `e2e/tests/pNN-<area>.spec.ts` | `e2e/tests/p03-orders.spec.ts` |
| Playwright test title | `<ID> <sentence> @PNN [@tags]` | `E2E-03-01 manager creates a printing order @P03` |
| Test IDs | `UT-NN-xx` (unit), `E2E-NN-xx` (end-to-end), `VT-NN-xx` (Vitest) | `UT-06-04` |
| `data-testid` | kebab-case, `<area>-<element>` | `order-status-badge` |
| API routes | `/api/<plural-resource>`; actions `POST /api/orders/{id}/actions/{action-kebab}` | `/api/orders/7/actions/start-design` |
| Error codes | `UPPER_SNAKE`, catalog in [02-backend-guide.md §7](02-backend-guide.md#7-error-codes) | `ORDER_MATERIALS_NOT_READY` |
| Branches | `phase/PNN-short-name` | `phase/P03-orders-intake` |

Write the test ID as a comment on the first line of each test body: `// UT-03-04`.

## 3. Code style

- **Backend:** nullable enabled, warnings as errors, file-scoped namespaces, `record` for DTOs and commands, async all the way, `TimeProvider` for current time (never `DateTime.Now`), `decimal` for money and quantities.
- **Frontend:** TypeScript `strict`, no `any`, function components, Ant Design components only (no other UI kit), text only through i18n keys (no hard-coded user-facing strings).
- **Formatting:** `dotnet format` and Prettier + ESLint run in CI; a formatting failure fails the build.

## 4. Commits

- One task (or a tight group of tasks) per commit, always with tests and code together.
- Message: `PNN: <task id> <what changed>`, for example `P03: T03-04 add order number generator`.
- Never commit secrets, `.env` files, the SRS or the quotation.

## 5. Phase gate (definition of done)

A phase is **done** only when all of these are true:

1. Every test listed in the phase file exists with the exact ID and name, and passes.
2. All tests of all earlier phases still pass (full regression).
3. Every E2E test in the phase passed on **all four viewports** (desktop, tablet, mobile, small), except tests explicitly tagged `@desktop-only`.
4. No horizontal page scroll on any page touched in the phase, on any viewport (checked by the shared helper).
5. CI is green on the phase branch.
6. The phase file's "Exit checklist" is ticked and committed.

Run the gate locally:

```powershell
./scripts/verify-phase.ps1 -Phase P03     # this phase's tests, then full regression
```

## 6. When stuck

1. Re-read the phase file and the guide section it references.
2. Check the SRS reference IDs.
3. Write the problem in `## Open questions` in the phase file and stop. Do not guess on business rules.
