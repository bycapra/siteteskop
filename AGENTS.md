# AGENTS.md — Siteteskop

Guidance for AI coding agents (and humans) working in this repository. Read this before changing code.

## Project

Siteteskop is a multi-tenant (SaaS) property/site management application for Turkish apartment
buildings and residential complexes ("site yönetimi"). Features are added **module by module**.

- **UI and user-facing messages are in Turkish.** Code, identifiers and comments may be English or
  Turkish; existing code uses English identifiers with Turkish XML doc comments and error messages.
- Monorepo, single git repository:

| Path         | What                                                        |
|--------------|-------------------------------------------------------------|
| `backend/`   | .NET 10 Web API, PostgreSQL, EF Core, ASP.NET Identity + JWT |
| `frontend/`  | Vite + React + TypeScript + MUI (see `frontend/README.md`)   |
| `docker-compose.full.yml` | Full stack (postgres + api + web/nginx); needs `.env` (see `.env.example`); project name `siteteskop-full` |
| `kullanim_kilavuzu/` | End-user manual in Turkish (Markdown), one file per menu area; see "User manual" below |
| `docker-compose.yml` | Local PostgreSQL 17 (db/user `siteteskop`, password `siteteskop_dev`, port 5432) |

Frontend and backend are **fully independent projects** (own README, `.gitignore`, dependencies,
build). They communicate **only over the HTTP API** (`/api/...`). Never make one reference the
other's files.

## Commands

```bash
docker compose up -d                          # start PostgreSQL (repo root)

cd backend
dotnet build                                  # must stay at 0 warnings, 0 errors
dotnet test                                   # integration tests (needs Docker running; uses Testcontainers)
dotnet tool restore                           # installs local dotnet-ef (10.0.16)

cd backend/src/Siteteskop.Api
dotnet run                                    # http://localhost:5080 , docs at /scalar
```

- Run the API **from its project folder** (`backend/src/Siteteskop.Api`); otherwise
  `appsettings.Development.json` is not picked up and the connection string is empty.
- Development auto-applies migrations and seeds SuperAdmin `admin@siteteskop.local` / `Admin12345`.
- Add a migration (from `backend/`):
  `dotnet ef migrations add <Name> -p src/Siteteskop.Api -s src/Siteteskop.Api -o Persistence/Migrations`
- When calling the API from Git Bash on Windows, `curl` mangles non-ASCII (Turkish) JSON bodies.
  Use Python/`urllib` or a UTF-8 file for manual tests.
- Auth endpoints are rate limited (10/min/IP). For scripted local testing start the API with
  `RateLimiting__AuthPermitPerMinute=1000`.

### Docker (full stack)

`docker compose -f docker-compose.full.yml up -d --build` (after `cp .env.example .env`). `backend/Dockerfile` publishes the API
(listens on 8080, `Database__MigrateOnStartup=true`), `frontend/Dockerfile` builds the SPA into nginx, which proxies `/api` to
`api:8080` (same origin, so no CORS). `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` keeps the real client IP for rate limiting.
The first-start `ERR ... __EFMigrationsHistory` log line is EF probing before the first migration; it is harmless.
Keep this compose's project name distinct from the dev `docker-compose.yml` (they would otherwise share the `pgdata` volume).
The web image is built from the **repo root** context (`dockerfile: frontend/Dockerfile`) because it also needs `kullanim_kilavuzu/`;
`frontend/Dockerfile.dockerignore` (BuildKit) limits the context to `frontend/` + `kullanim_kilavuzu/`. Its first stage
(`pandoc/core`) renders the manual to `/kilavuz/Siteteskop-Kullanim-Kilavuzu.docx`, served by nginx.

## Backend architecture (modular monolith)

```
backend/
  Directory.Build.props        net10.0, nullable, implicit usings (shared by all projects)
  Directory.Packages.props     Central Package Management — ALL package versions live here
  src/
    Siteteskop.Api/            Program.cs (module list, pipeline), migrations, OpenAPI transformers
    Siteteskop.Shared/         Cross-cutting core (no business features)
      Domain/                  BaseEntity, ITenantEntity
      Identity/                AppUser, AppRole, SystemRoles, SiteRole enum
      MultiTenancy/            ITenantContext, TenantMiddleware, ISiteMembershipResolver, ISiteDirectory
      Reports/                 report document model, PDF (QuestPDF) + Excel (ClosedXML) renderers, embedded Noto Sans fonts
      Security/                ICurrentUser, AppClaims, Policies + SiteRoleHandler
      SiteStructure/           IUnitDirectory, IUnitDeletionGuard (cross-module unit access)
      Persistence/             AppDbContext (single context), IDataSeeder
      Errors/                  AppException family, GlobalExceptionHandler (ProblemDetails)
      Web/                     ValidationFilter / .Validate<T>(), PagedResult, PageQuery
      Modules/                 IModule, ModuleCatalog
    Modules/
      Identity/                auth, tokens, users, site memberships
      Sites/                   sites, blocks, units (bağımsız bölüm), residents
      Dues/                    accruals (aidat/tahakkuk), payments (tahsilat), unit ledger (cari), late fees
      Treasury/                cash/bank accounts (kasa/banka), expense & other-income entries (gider/gelir), categories
      Announcements/           announcements (duyurular): audience, schedule, pin, importance, attachments, read tracking
      Reservations/            common areas and hourly reservations
      Maintenance/             maintenance requests (arıza/talep): status flow, assignment, comments/internal notes, attachments, expense links
      WorkTasks/               work tasks (görevler): calendar/interval/one-off tasks, marking done/skipped, today/history/summary
      Documents/               document archive (belgeler): categories, per-document visibility, one file each
      Governance/              polls (anketler), one vote per unit; general assembly (genel kurul): roster, quorum, votes, minutes
  tests/Siteteskop.IntegrationTests/
```

Each module is a class library with `Domain/ Application/ Infrastructure/ Endpoints/` folders and a
`<Name>Module : IModule` class that registers services (`AddServices`) and Minimal API endpoints
(`MapEndpoints`). Modules reference **only `Siteteskop.Shared`, never each other.** Cross-module needs go
through interfaces declared in Shared and implemented by the owning module (examples:
`ISiteMembershipResolver` is implemented by Identity, `ISiteDirectory`, `ISiteResidency` and `IUnitDirectory` by Sites,
`IUnitDeletionGuard` and `ICashMovementSource` by Dues (Maintenance and Governance also implement `IUnitDeletionGuard`), `ICashAccountDirectory`
and `ICashEntryDirectory` by Treasury).
Shared also holds cross-cutting rules: `Shared/Validation` (`PhoneRules`, `IbanRules`) and `Shared/Domain/SiteClock` (today, UTC+3),
and cross-cutting infrastructure: `Shared/Files/IFileStorage` (uploaded files; `LocalFileStorage` writes to `Storage:LocalPath`) and
`Shared/Files/UploadRules` (extension whitelist, 10 MB limit, file name cleaning; used by Announcements and Maintenance).

### Adding a module

1. `src/Modules/<Name>/Siteteskop.Modules.<Name>.csproj` (class library, `FrameworkReference Microsoft.AspNetCore.App`, reference Shared). Add it to the `.sln` and reference it from the Api project.
2. Implement `<Name>Module : IModule`. Register validators with
   `services.AddValidatorsFromAssembly(..., includeInternalTypes: true)`.
3. Put EF mappings in `IEntityTypeConfiguration<T>` classes inside the module (scanned automatically).
4. Add `new <Name>Module()` to the `modules` array at the top of `Program.cs`.
5. Create a migration, write integration tests, update `backend/README.md`, this file and the user manual (`kullanim_kilavuzu/`).

### Persistence rules

- **One `AppDbContext`** (`IdentityDbContext<AppUser, AppRole, Guid>`) in Shared, one migration history in
  `Siteteskop.Api/Persistence/Migrations`. Modules access data via `db.Set<T>()`.
- PostgreSQL with **snake_case** naming (EFCore.NamingConventions). Table names are set explicitly
  (`b.ToTable("units")`). Enums are stored as strings (`HasConversion<string>()`).
- Postgres-specific functions are fine (Npgsql lives in Shared): use `EF.Functions.ILike` for search.
- Entities derive from `BaseEntity`: `Guid Id` (`Guid.CreateVersion7()`), `CreatedAt/By`,
  `UpdatedAt/By`, `IsDeleted/DeletedAt/DeletedBy`. Audit fields are filled in `SaveChanges`; do not set them manually.
- **Soft delete only.** `db.Remove(entity)` is converted to `IsDeleted = true`. A global query filter
  hides deleted rows. Unique indexes must be filtered: `.HasFilter("is_deleted = false")`.
- Money/financial records are immutable ledger entries: mark them `IImmutableEntity` (Shared/Domain). `AppDbContext`
  throws on update/delete of such entities. Corrections are reversing entries, never edits or deletes.
- A table may need a FK to another module's table (e.g. `accrual_lines.unit_id` → `units`). Do not reference the other
  module's entity; add the FK by hand in the migration (EF does not know it, so later migrations leave it alone) and
  guard deletes through a Shared interface (`IUnitDeletionGuard`).

### Multi-tenancy (critical: read before touching queries)

- Tenant = **Site**. Any entity that belongs to a site implements `ITenantEntity` (`Guid SiteId`).
- The client sends the active site in the **`X-Site-Id`** header. `TenantMiddleware` (after
  authentication, before authorization) verifies the user's membership. If the user is not a member,
  it returns 403. If a SuperAdmin selects a site that does not exist, it returns 404.
- `AppDbContext` adds a global filter on every `ITenantEntity`: only the active site's rows are returned.
  A SuperAdmin with **no** site selected bypasses the filter (sees everything). A normal user with no
  site selected sees nothing.
- On save, a new `ITenantEntity` with empty `SiteId` gets the active site. Writing a row whose `SiteId`
  differs from the active site throws 403.
- Tenant-scoped endpoints (`/api/blocks`, `/api/units`, `/api/members`) take the site from the header,
  **not from the route**. Keep new tenant-scoped resources consistent with this.
- `Site` itself and `SiteMembership` are **not** `ITenantEntity`. Access to them is checked in services
  via `ISiteMembershipResolver` / `ICurrentUser`.
- ⚠️ `IgnoreQueryFilters()` disables **all** filters of the whole query, including soft delete, even when
  used inside a subquery. Use it only in a separate query, always add `!x.IsDeleted` manually, and
  restrict to IDs the caller is already authorized for (see `SiteService.ProjectAsync`).
- Every new tenant-scoped feature needs an isolation test in `TenantIsolationTests` style:
  a user of site A must get 403/404 for site B's data through every endpoint.

### Auth & authorization

- ASP.NET Identity (`AddIdentityCore`) + JWT bearer. `MapInboundClaims = false`. Claims: `sub`, `email`,
  `name`, `role` (see `AppClaims`). System role: `SuperAdmin` (Identity role).
- Site roles (`SiteRole`): `SiteManager`, `Accountant`, `Staff`, `Owner` (malik), `Tenant` (kiracı),
  stored in `SiteMembership(UserId, SiteId, Role)`. A user can be a member of many sites.
- Policies (`Shared/Security/Policies.cs`). Use these on endpoints instead of ad-hoc checks:

| Policy           | Allowed                                                    |
|------------------|------------------------------------------------------------|
| `SuperAdmin`     | system admin                                               |
| `SiteManagement` | `SiteManager` of active site, or SuperAdmin                |
| `SiteStaff`      | `SiteManager`, `Accountant`, `Staff`, or SuperAdmin        |
| `SiteFinance`    | `SiteManager` or `Accountant` of active site, or SuperAdmin |
| `SiteMember`     | any member of active site (residents included)             |

  Site policies fail when no site is selected.
- Access token: 15 min. Refresh token: 7 days, stored as SHA-256 hash, rotated on every refresh. Reusing
  a revoked token revokes all of the user's tokens.
- Lockout: 5 failed attempts, then 10 min. Password: min 8 chars, digit and lowercase required.
- Membership guards: a user cannot change or remove their own membership. The last `SiteManager` of a
  site cannot be removed or demoted (SuperAdmin exempt). Only SuperAdmin can deactivate a site.

### API conventions

- Minimal APIs, grouped per resource with `.WithTags(...)`. Route prefix `/api/<plural>`.
- Request/response types are `record`s in the module's `Application/Contracts.cs`, together with their
  FluentValidation validators (`internal sealed class XValidator : AbstractValidator<X>`). Attach
  validation with `.Validate<TRequest>()`.
- Create returns `201 Created` with location; delete returns `204`. Lists that can grow use
  `PagedResult<T>` + `PageQuery` (`page`, `pageSize` ≤ 200). Query objects are bound with `[AsParameters]`.
- JSON: camelCase, **enums as strings**. Validation error keys are camelCase
  (`ValidatorOptions.Global.PropertyNameResolver` in `Program.cs`).
- Errors: throw `NotFoundException`, `ConflictException`, `ForbiddenException`, `UnauthorizedException`,
  or `AppValidationException(field, message)` from services. `GlobalExceptionHandler` converts them to
  RFC 7807 `application/problem+json` (with `traceId`). Don't return error results manually.
- Messages shown to users are Turkish and written in services/validators.
- Business logic lives in `Application/*Service` classes (scoped, injected into endpoint lambdas).
  Endpoints stay thin.
- OpenAPI (built-in, Microsoft.OpenApi v2) + Scalar UI in Development. Transformers add the Bearer scheme
  and an optional `X-Site-Id` header parameter.

### Configuration

`appsettings.json` intentionally has empty secrets. `Jwt:Key` (≥ 32 chars) is validated on start.
Development values are in `appsettings.Development.json`. Keys: `ConnectionStrings:Default`,
`Jwt:*`, `Database:MigrateOnStartup`, `Database:SeedOnStartup`, `Seed:SuperAdmin:*`,
`Cors:AllowedOrigins` (dev: `http://localhost:5173`), `RateLimiting:AuthPermitPerMinute`, `Serilog`,
`Storage:LocalPath` (uploads; default `<content root>/data/files`, gitignored; Docker: `/app/data/files` on the `files` volume;
tests use a temp folder).

### Packages

- Central Package Management: add `<PackageReference Include="X" />` **without a version** in the csproj
  and put the version in `backend/Directory.Packages.props`.
- Stay on **.NET 10**. NuGet already offers 11.x packages that do not support net10.0, so pin 10.x
  versions explicitly. Microsoft packages are pinned to `10.0.16` (security fixes).
  `CentralPackageTransitivePinningEnabled` is on: a `PackageVersion`
  entry also pins that package when it comes in transitively (used for `Microsoft.Bcl.Cryptography`, pulled in by
  `Microsoft.IdentityModel.Tokens`). Keep `dotnet build` free of NuGet audit warnings (NU190x). Npgsql EF `10.0.4`, EFCore.NamingConventions `10.0.1`, Serilog.AspNetCore `10.0.0`.

## Testing

- `tests/Siteteskop.IntegrationTests`: xUnit + `WebApplicationFactory<Program>` + Testcontainers
  PostgreSQL. One container is shared through `ApiFixture` (`[Collection(ApiCollection.Name)]`).
- Test settings are injected with `UseSetting(...)` (not `ConfigureAppConfiguration`), because
  `Program.cs` reads configuration before `Build()`.
- Tests must not depend on each other: each test creates its own site(s) via `TestData` helpers
  (`CreateSiteWithBlockAsync`, `CreateMemberAsync`, `CreateUnitAsync`).
- Prefer end-to-end HTTP tests that cover authorization and tenant isolation, not only the happy path.
- Time-based rules (e.g. the 3-day auto-close) are tested by moving a timestamp back with `ApiFixture.ExecuteSqlAsync`
  (raw SQL against the test DB, positional `$1` parameters). Do not swap `TimeProvider`: JWT validation uses it too.

## Residents & bulk delete

- `UnitResident` (Sites module, `ITenantEntity`) links a user to a unit as `Owner` (malik) or `Tenant` (kiracı) with optional
  `MoveInDate`/`MoveOutDate`; `MoveOutDate == null` means current. The user must be an active member of the unit's site
  (checked via `ISiteMembershipResolver`). One current record per (unit, user) — partial unique index. Deleting a unit removes its residents.
  Removing a site member (single or bulk) **closes** their current resident records in that site (`MoveOutDate` = today,
  Turkey time UTC+3) in the same transaction; history is kept. This goes through `ISiteResidency` (Shared, implemented by Sites,
  stages changes only; the caller saves). A closed record cannot be reopened (`MoveOutDate = null`) unless the user is still a member.
- `POST /api/{units|blocks|members|residents}/bulk-delete` take `{ ids }` (`BulkDeleteRequest` in Shared, max 500) and are
  all-or-nothing: any unknown/other-site id → 404; blocks with units → 409; members: self and last manager are protected. Requires `SiteManagement`.

## Dues / accruals (aidat, tahakkuk)

- `Accrual` (header) + `AccrualLine` (one per unit), both `ITenantEntity` + `IImmutableEntity`. Debt is written to the
  **unit**, not the person. Endpoints `/api/accruals` (policy `SiteFinance`): list (paged; `kind`, `year`, `status`, `search`),
  `GET {id}` (with lines), `POST preview`, `POST` (201, returns an array), `POST {id}/reverse` (`{ reason }`), `GET by-unit/{unitId}`.
- Kinds: `Dues` (period year/month required, `monthCount` 1–12 creates one accrual per month, dates shift by month,
  title defaults to "Aidat - Ocak 2027"), `Extra`, `Other` (title required, single).
- Distribution `Equal | GrossArea | NetArea | LandShare` × basis `Total` (split with largest-remainder, lines sum to the
  kuruş) or `PerUnit` (per unit / per m²; not allowed with LandShare). Scope filters: `unitTypes`, `blockIds`.
  Units missing the needed data → 400 listing them.
- Status is derived: `Reversal` (has `ReversalOfId`), `Reversed` (a reversal points to it), else `Active`. One reversal per
  accrual (filtered unique index). Only one non-reversed `Dues` accrual per period → 409.
- Units with accrual lines or payments cannot be deleted (409).

## Collections & unit ledger (tahsilat, cari) — also in the Dues module

- Lives in Dues on purpose: accruals, payments and allocations form one ledger and are matched in one module.
- `Payment` (per unit, `ReceiptNo` increasing per site, `PaymentDate` not in the future) + `PaymentAllocation`
  (payment → accrual line, kind `Principal | LateFee | LateFeeWaiver`), both `ITenantEntity` + `IImmutableEntity`.
  Policy `SiteFinance`. Endpoints `/api/payments` (list: `unitId`, `from`, `to`, `method`, `status`, `search`; `GET {id}`;
  `POST preview`; `POST` → 201 `{ payment, allocations }`; `POST {id}/reverse`) and `/api/ledger` (`summary`, `units`
  with `search`/`blockId`/`onlyDebtors`/`sort=debt`, `units/{unitId}` with open items + statement).
- Allocation (`Application/Ledger.cs`, `Allocator`): accrued late fees first, then principal, both oldest due date first
  (TBK md. 100). The remainder is **advance**; `Allocator.ApplyAdvances` applies it to open debt, dated at the payment's
  date. It runs after accrual create, accrual reverse and payment reverse.
- Late fee (KMK md. 20): 5% per month on overdue principal, daily (month = 30 days), simple, computed on the fly
  (`LineState.AccruedFee`); only collected/waived amounts are stored. Fee due = accrued − (collected + waived), min 0.
- Reversals: a payment reversal is a negative payment with the **same date** + negated net allocations (debts reopen as if
  never paid). An accrual reversal negates all allocations to its lines (the money becomes advance again, then re-applied).
- Balance = Σ accrual lines + Σ collected fees − Σ payments (+ debt, − advance) = open principal − advance.
- Ledger writes (payment create/reverse, accrual create/reverse) run in a transaction holding a per-site Postgres
  advisory lock (`LedgerLoader.LockSiteAsync`) for receipt numbers and against double allocation.
- Ledger reads load the site's lines/allocations into memory (`LedgerLoader`). Fine for hundreds of units; revisit
  (snapshots/SQL aggregation) if sites get very large.
- Dashboard reads: `GET /api/ledger/monthly?months=` (SiteFinance; accrued by `AccrualDate`, collected by `PaymentDate`,
  net of reversals, one row per month, `SiteClock.LastMonths` validates 1–24) and `GET /api/ledger/mine` (SiteMember; the
  caller's current residencies via `ISiteResidency.ListCurrentAsync`, one row per unit, owner relation preferred —
  `CurrentResidentInfo.IsOwner`; balance, `dueNow` = open principal + fee due, open items; empty list if none).
- Every payment has an `AccountId` (cash/bank account, Treasury). `PaymentRequest.accountId` is optional: empty →
  the site's default account (`ICashAccountDirectory.ResolveForEntryAsync`). Inactive/unknown/other-site account → 400
  (`accountId`). FK `payments.account_id → cash_accounts` is hand-written in `AddTreasury`.

## Treasury (kasa/banka, gider/gelir)

- Module `Treasury`. Policy `SiteFinance` for everything. `CashAccount` (Cash | Bank, optional bank name + IBAN, one
  `IsDefault` per site — filtered unique index; default cannot be deactivated/deleted), `CashCategory` (Kind
  Expense | Income, site-defined), `CashEntry` (expense or non-dues income; `ITenantEntity` + `IImmutableEntity`,
  reversal = negative entry with the same date, one per entry).
- Defaults are created lazily (`TreasuryDefaults.EnsureAsync`) the first time a site lists accounts/categories or posts a
  payment: a "Kasa" default account + a ready-made category list (only if the site never had categories, deleted
  included). Migration `AddTreasury` created "Kasa" for sites that already had payments and linked them.
- Balance = payments (`ICashMovementSource`, from Dues) + income − expense. Starts at 0 (no opening balance, no transfers
  between accounts yet: the user chose not to include them). Negative balances are allowed (the UI warns).
- Accounts/categories with movements cannot be deleted (409) — deactivate instead. A used category's kind cannot change.
- Endpoints: `/api/cash-accounts` (CRUD, list has balances), `/api/cash-categories` (`?kind=`, CRUD),
  `/api/cash-entries` (list → `{ items, totalCount, page, pageSize, totals: { income, expense, net } }` with `kind`,
  `accountId`, `categoryId`, `from`, `to`, `status`, `search`; `GET {id}`; `POST`; `POST {id}/reverse`;
  `GET monthly?months=` → income/expense per month, net of reversals).

## Announcements (duyurular)

- Module `Announcements`. `Announcement` (`ITenantEntity`, editable, soft delete): title, body (≤ 10 000), `Importance`
  Normal | Important | Urgent, `IsPinned`, `PublishAt` (empty → now), optional `ExpiresAt` (> PublishAt), `BlockIds`
  (`uuid[]`; empty = whole site). Status is derived: `Scheduled` (PublishAt in future), `Expired`, else `Published`.
  `AnnouncementRead` (one per announcement+user, filtered unique index) and `AnnouncementAttachment` (≤ 5 per announcement,
  ≤ 10 MB each, extension whitelist; content type is set by the server, file name sanitized; content in `IFileStorage`).
- Visibility: staff (`SiteStaff` roles + SuperAdmin) see everything. Residents see only published ones targeted to the
  whole site or to a block where they **currently** live (`ISiteResidency.ListCurrentAsync`); anything else → 404
  (detail, read, attachment download).
- Read stats (`readCount`/`audienceCount`, `GET {id}/readers`) are for staff only; the audience is the site's active
  Owner/Tenant members reached by the announcement (`ISiteMembershipResolver.ListMembersAsync` + current residencies).
  Staff are not counted. Opening the detail in the UI calls `POST {id}/read`.
- Endpoints `/api/announcements` (group policy `SiteMember`; writes + readers need `SiteStaff`): list (paged; `search`,
  `status` (staff only), `importance`, `unreadOnly`; pinned-and-published first, then newest), `GET unread-count`,
  `GET {id}`, `POST {id}/read` (204, idempotent), `GET {id}/readers`, `POST`, `PUT {id}`, `DELETE {id}`,
  `POST {id}/attachments` (multipart field `files`, antiforgery disabled — JWT API), `GET|DELETE {id}/attachments/{attId}`.
- Hand-written FKs in `AddAnnouncements`: `site_id → sites` on the three tables, `announcement_reads.user_id → users`.
- nginx `client_max_body_size` is 12m for uploads; the UI uploads one file per request.

## Maintenance requests (arıza/talep)

- Module `Maintenance`. `MaintenanceRequest` (`ITenantEntity`, editable, never deleted, only cancelled): `Number` increasing per
  site (filtered unique index; assigned under a per-site advisory lock `pg_advisory_xact_lock(class, key)` — two-int key space,
  separate from the ledger lock), title, description (≤ 4000), `CategoryId`, `Priority` Low | Normal | High | Urgent,
  `UnitId` (null = common area), `Location`, `ReporterUserId`, `Status`, `ResolvedAt/ClosedAt/CancelledAt`, `AssigneeUserId`,
  `Contractor` (free text). `MaintenanceEvent` (timeline: Comment | InternalNote | StatusChange | Assignment | ExpenseLinked |
  ExpenseUnlinked; `ByStaff` stored at write time), `MaintenanceAttachment` (request-level or on a comment via `EventId`;
  ≤ 10 per request), `MaintenanceExpense` (request ↔ Treasury `CashEntry`; one request per cash entry, filtered unique
  index; removable link), `MaintenanceCategory` (site-defined, lazy defaults like Treasury).
- Status flow and permissions live in `MaintenanceService.Transitions` (single source; the detail returns `actions` so the UI
  shows only allowed buttons). Staff (SiteManager/Accountant/Staff + SuperAdmin): Open ⇄ InProgress → Resolved; Resolved →
  InProgress | Closed. Cancel: SiteManager/Accountant (Open/InProgress). Reporter: cancel own Open; Resolved → Closed
  (confirm) or → Open (objection). Note required for cancel and objection. Not allowed for this user → 403, impossible → 409.
- **Auto-close:** `Resolved` + `ResolvedAt` older than 3 days (`MaintenanceRequest.AutoCloseDays`) is reported as `Closed`
  (derived on read, also in list filters/summary; no background job). The detail adds a synthetic `isAuto` timeline row.
- Visibility: staff see all. Residents see requests they reported plus **all** common-area requests (user decision); the
  reporter's name is hidden from other residents; anything else → 404. Only the reporter and staff comment/attach.
  Internal notes, their attachments and expense events are hidden from non-staff / non-finance. Expenses and `totalCost`
  (reversed cash entries excluded) are returned only to SiteManager/Accountant.
- Residents open requests only for units they currently live in (`ISiteResidency`); staff may open for any unit and on
  behalf of an active member (`reporterUserId`). Units with requests cannot be deleted (`MaintenanceUnitDeletionGuard`).
- Endpoints `/api/maintenance-requests` (group `SiteMember`): list (paged; `search` incl. `#number`, `status`, `activeOnly`,
  `categoryId`, `priority`, `scope` Unit|Common, `unitId`, `assigneeUserId`, `assignedToMe`, `mine`), `GET summary`,
  `GET unit-options`, `GET reporters` + `GET assignees` (SiteStaff), `GET {id}`, `POST`, `PUT {id}`, `POST {id}/status`,
  `PUT {id}/assignment` (SiteFinance), `POST {id}/comments`, `POST {id}/attachments` (multipart `files` + optional `eventId`),
  `GET|DELETE {id}/attachments/{attId}`, `POST {id}/expenses` + `DELETE {id}/expenses/{cashEntryId}` (SiteFinance).
  `/api/maintenance-categories` (list SiteMember — residents get active only; writes SiteFinance).
- Hand-written FKs in `AddMaintenance`: `site_id → sites` (5 tables), `unit_id → units`, `reporter_user_id`/`assignee_user_id → users`,
  `cash_entry_id → cash_entries`.

## Work tasks (görevler)

- Module `WorkTasks` (not `Tasks`: avoids clashing with `System.Threading.Tasks.Task`). Internal tracking for management:
  group policy `SiteStaff` (residents 403). Definitions, skip and activate/deactivate need `SiteManagement`; marking done:
  SiteManager | Staff | SuperAdmin (Accountant 403 "Muhasebe rolü görevleri işaretleyemez.").
- `WorkTask` (title, description, location, `Kind` Calendar | Interval | OneOff, `IsActive`, optional `EndDate` inclusive),
  `WorkTaskSchedule` (rule version `[ValidFrom, ValidTo)`, `AssigneeUserId`, `Frequency` Daily | Weekly | Monthly, `Weekdays`
  `int[]` 1=Mon…7=Sun, `MonthDay` 1–31 → last day if the month is shorter, `IntervalDays`, `DueDate`), `WorkTaskRecord`
  (`OccurrenceDate`, `Kind` Done | Skipped, `DoneOn` Turkey date, `ByUserId`, `Note`; one per task+date, filtered unique
  index; undo = soft delete), `WorkTaskAttachment` (≤ 5 per record).
- **Occurrences are never stored.** `Application/Occurrences.cs` (pure, unit-tested in `OccurrencesTests`) derives them from
  the versions; only records are stored. Calendar: undone past date → `Missed`, today → `Pending`, `DoneOn > date` → `Late`.
  Interval: next due = last record's `DoneOn` + current interval (no record → open version's `ValidFrom`), past → `Overdue`.
  OneOff: due date, `Skipped` shows as `Cancelled`. A rule/assignee change closes the open version today and opens a new one
  (same-day second change edits in place), so past statuses never change. Deactivate closes the open version; activate opens
  a new one from today. Inactive task: schedule change 409; kind change on a task with records 409, and on a Calendar task with past days (missed days would vanish) 409. `EndDate` may not be set in the past (an unchanged past one is accepted); clearing/extending a past one closes the versions at the old end and restarts from today.
- Marking: calendar `date` (default today) ≤ today and ≥ today − 30; interval/one-off use the server's next due. Writes run
  under `pg_advisory_xact_lock(0x575453, siteId hash)`. Undo: the marker on the same day, SiteManager any time.
  An assignee who is no longer an active SiteManager/Staff is treated as unassigned on open work (Pending/Overdue); past occurrences keep the original assignee's name. Record author names also come from
  `AppUser` (SuperAdmin is not a site member).
- Endpoints `/api/work-tasks`: list (paged; `search`, `active`, `assigneeUserId`, `kind`), `GET assignees`, `GET today?mine=`
  (today + missed of the last 7 days + overdue + one-offs due within 7 days), `GET history` (`from`, `to` ≤ 1 year, `taskId`,
  `userId`, `status`; counts done/late/skipped/missed; Pending/Overdue excluded), `GET summary` (`todayTotal`/`todayDone` = occurrences dated today,
  `missedThisWeek`, `overdue`, `openForMe` = my Pending ≤ today + Overdue), `GET {id}` (task + versions + last 30 days),
  `POST`, `PUT {id}`, `POST {id}/deactivate|activate`, `DELETE {id}` (409 with records), `POST {id}/records`,
  `DELETE {id}/records/{recordId}`, `POST|GET|DELETE {id}/records/{recordId}/attachments[/{attId}]`.
- Hand-written FKs in `AddWorkTasks`: `site_id → sites` (4 tables), `work_task_schedules.assignee_user_id`,
  `work_task_records.by_user_id → users`.
- Frontend `/gorevler` (`modules/work-tasks`): tabs Bugün / Görevler (SiteManager) / Geçmiş, detail `/gorevler/:id`, nav badge
  `openForMe`, `WorkTasksWidget` on the staff dashboard; call `invalidateWorkTasks(qc)` (`shared/api/invalidate.ts`) after changes.

## Documents (belgeler, belge arşivi)

- Module `Documents`. `Document` (`ITenantEntity`, editable, soft delete): title, `CategoryId`, `DocumentDate`, description,
  `Visibility` Management | Residents, and exactly one file (`IFileStorage` + `UploadRules`; never replaced after upload).
  `DocumentCategory` is site-defined with lazy defaults like Maintenance; a used category cannot be deleted (409), an
  inactive one is accepted only for a document already in it.
- Visibility has one source, `DocumentAccess.VisibleDocuments`: SiteManager, Accountant and SuperAdmin see everything;
  **Staff**, Owner and Tenant see only `Residents` documents (user decision). Hidden → 404, never 403. The category list
  for them contains only categories that have a document they can see, so a name does not reveal a hidden document.
  `Management` is enum value 0 on purpose: a request without `visibility` must not open the document.
- Endpoints `/api/documents` (group `SiteMember`): list (paged; `search`, `categoryId`, `visibility`; newest `DocumentDate`
  first), `GET {id}`, `GET {id}/file`, `POST` (multipart: fields + one file in `files`, one request, so no document without a
  file; SiteFinance), `PUT {id}` (JSON, SiteFinance), `DELETE {id}` (SiteManagement). `/api/document-categories` (writes SiteFinance).
- `DocumentRequest` is a property record: the minimal API form mapper treats positional constructor parameters as required.
- Hand-written FKs in `AddDocuments`: `site_id → sites` (2 tables).
- Frontend `/belgeler` (`modules/documents`) for every member; call `invalidateDocuments(qc)` (`shared/api/invalidate.ts`) after changes.

## Governance / Polls (anketler) and general assembly (genel kurul)

Design: `docs/superpowers/specs/2026-12-26-anket-genel-kurul-design.md`.

### Polls (anketler)

- `Poll`, `PollOption`, `PollVote` (one per poll+unit, filtered unique index; changing a vote updates the row).
- Status is derived by `Poll.StatusAt(now)`: `Draft` → `Open` → `Ended` (`EndsAt` passed or `ClosedAt`), or `Cancelled`. No background job.
- The right to vote comes from the **current residency, not the role** (`ISiteResidency.ListCurrentAsync`): `Owners` = owner records,
  `Residents` = owners + tenants. One vote per unit; co-residents share it and the last choice counts.
- **Privacy (user decision):** option counts are `null` until the poll has ended, for managers too, and stay `null` when cancelled.
  No response maps a unit to an option except the caller's own units (`myUnits`), and there only if the caller cast the vote or was
  already linked when it was last changed (`SeesChoice`, `CurrentResidentInfo.RecordedAt`); otherwise a manager could link themselves
  to a unit and read its vote. Do not add one, including in logs, exports or reports.
- Visibility: SiteManager, Accountant and SuperAdmin see all; others only published polls they may vote in, otherwise 404.
- `EligibleUnits` = units with an eligible current resident ∪ units that voted, so turnout never exceeds the total. For an ended or
  cancelled poll the residents are those at `Poll.FinishedAt` (`ISiteResidency.ListAtAsync`), so later moves do not change the total.
- Published polls cannot be edited or deleted; only extended, closed or cancelled. Writes take `pg_advisory_xact_lock(0x504F4C, siteId hash)`
  and re-check the status inside it. Units with votes cannot be deleted (`PollUnitDeletionGuard`).
- Endpoints `/api/polls` (group `SiteMember`; management `SiteManagement`): list (paged; `status`; open first), `GET pending-count`, `GET {id}`,
  `POST`, `PUT|DELETE {id}` (draft only), `POST {id}/publish|close|cancel`, `PUT {id}/end`, `PUT {id}/votes/{unitId}`.
- Hand-written FKs in `AddPolls`: `site_id → sites` (3 tables), `poll_votes.unit_id → units`.
- Frontend `/anketler`, `/anketler/:id` (`modules/polls`), nav badge = polls awaiting my vote; call `invalidatePolls(qc)` after changes.

### General assembly (genel kurul)

- Votes are cast **in the hall** (user decision); the app does the roster, quorum, tally, suggested result and paperwork. There is no
  endpoint for an owner to vote. The call in the app is not a legal notice and the minutes do not replace the notarised decision book;
  screens, PDFs and the manual say so.
- Entities: `Assembly`, `AssemblyAgendaItem`, `AssemblyOwner`, `AssemblyUnit`, `AssemblyAttendance` (per round), `AssemblyVote`, `AssemblyEvent` (history).
  Stored status: `Draft` → `Called` → `Open` → `Completed`, or `Cancelled`; `Completed` → `Open` with a reason (`reopen`). A meeting that was once
  completed cannot be cancelled or adjourned, and its decisions are hidden from members until it is completed again.
- All rules are in pure classes: `AssemblyMath` (KMK 634), `LandShare` (exact `BigInteger` fractions, never decimals), `AssemblyRoster`,
  `AssemblyDocuments`. One vote per unit, one owner at most 1/3 of all votes. First-meeting quorum: more than half of the owners **and** of the
  land share. Decision types: `Ordinary` (> half of attending votes; `Excluded` owners stay in that denominator), `Majority` (> half of all owners
  and land share), `FourFifths`, `Unanimous`, `Info` (no vote). Missing land share → quorum/suggestion `Unknown`/`null`, never a guess.
- Proxy limits: ≤ 40 units → at most 2 owners per proxy; larger → at most 5% of votes; exceeded → 400. A proxy who is on the list must attend in
  person; a typed name equal to exactly one listed owner counts as that owner.
- Roster comes from current `Owner` residencies. Units with the same set of users form one owner (`UserIds uuid[]`, co-owners). A unit without a record
  is its own nameless owner; its name is typed by hand and suggested next time. A unit with a record cannot be overridden (400). The list is
  frozen at `start`; afterwards only a missing name may be filled in. `rosterOutdated` tells the UI that records changed.
- The second meeting is 7–15 calendar days after the first (else 400 `secondAt`); less than 15 days' notice only warns. `adjourn` needs a missing or
  unknown quorum, keeps round 1 attendance and deletes round 1 votes. A missing quorum does not block saving votes; it is printed in the minutes.
- Votes request must list exactly the attending owners, else 409. An attendance change clears `SavedAt` of voted items but keeps the votes. A result
  different from the suggestion needs `resultNote`.
- Visibility: SiteManager, Accountant, SuperAdmin see all; current owners from the call on; other members only `Completed`; otherwise 404. Names,
  attendance, notes and single votes are only in `management`/management fields, `null` for everyone else. Do not leak them elsewhere.
- Writes take `pg_advisory_xact_lock(0x41534D, siteId hash)` and re-check the status inside it. Units on any list cannot be deleted (`AssemblyUnitDeletionGuard`).
- Endpoints `/api/assemblies` (group `SiteMember`): list (paged; `status`), `GET {id}`; `SiteManagement`: `POST`, `PUT {id}` (Draft, Called), `DELETE {id}` (draft only),
  `PUT {id}/owners`, `POST {id}/owners/refresh`, `POST {id}/call|start|adjourn|complete`, `POST {id}/reopen|cancel` (`{ reason }`), `PUT {id}/board`,
  `PUT {id}/attendance` (changes only, so several devices can mark), `POST {id}/agenda/{itemId}/preview`, `PUT {id}/agenda/{itemId}/votes`;
  `SiteFinance`: `GET {id}/documents/call|attendance?round=|minutes` (PDF).
- Hand-written FKs in `AddAssemblies`: `site_id → sites` (7 tables), `assembly_units.unit_id → units`.
- Tests: `AssemblyMathTests` (no DB), `AssemblyTests`, `AssemblyDocumentTests`.
- Frontend `/genel-kurul`, `/genel-kurul/:id` (`modules/assemblies`); every write returns the full detail, which `useAssemblyChange` puts into the cache;
  call `invalidateAssemblies(qc)` after other changes.

## Reservations (ortak alan rezervasyonları)

- `Reservations` owns tenant-scoped `CommonArea` and `Reservation`. SiteMember reads the calendar, books for self
  and cancels own future slots. SiteManagement manages areas, sees names and may cancel any future slot in the site.
- `/api/common-areas` GET, POST, PUT {id}. `/api/reservations` GET day?areaId=&date=, GET mine (paged), POST, DELETE {id}.
  One hour per booking, today through day 29 (UTC+3), immediate confirmation. Serialize writes per site with an advisory
  lock and enforce slot uniqueness via filtered index. Cancellation is soft delete. Protect ongoing and upcoming bookings
  when changing availability. AddReservations includes manual FKs to sites and users.
- Frontend `/rezervasyonlar` in `modules/reservations`, query keys under reservations and active site ID.

## Reports (raporlar, PDF/Excel)

- **Placement rule:** no Reports module. Each report is built in the module that owns its data, from the same code the
  screens use (never a second calculation): Dues → `DuesReportService` (debtors, unit statement, my statement,
  collections), Treasury → `TreasuryReportService` (income-expense). Rendering is business-free in `Shared/Reports`:
  `ReportDocument` (header + sections `ReportTable` / `ReportKeyValues` / `ReportNote` / `ReportParagraph` / `ReportSignatures`; `ReportTable.MinRowHeight` leaves room for signatures),
  `ReportRenderer.Render(doc, format, fileBaseName)`, `ReportFormatting` (tr-TR: `1.234,56 ₺`, `dd.MM.yyyy`, ASCII `Slug`
  for file names), `IReportHeaderFactory` (active site name/address via `ISiteDirectory.GetHeaderAsync`, creator from
  `ICurrentUser.FullName`, time UTC+3).
- Request rules (`ReportRequest`): `?format=pdf` (default) | `xlsx`, else 400 `format`. `from`/`to` required except for
  the debtor list; `from ≤ to`, `to ≤ today`, span ≤ 5 years (400 with Turkish messages). Files are returned with
  `Results.File` (`Content-Disposition` with `filename` and `filename*`); nothing is stored.
- Endpoints (`.WithTags("Reports")`, all `GET`): `/api/reports/debtors?blockId=` (same set/order as
  `/api/ledger/units?onlyDebtors=true&sort=debt`; total debt = balance + late fee due; unknown/other-site block → 404), `/api/reports/unit-statement/{unitId}`,
  `/api/reports/collections?accountId=&method=` (oldest first; reversal rows show the reversed receipt no),
  `/api/reports/income-expense?accountId=` (dues collections via `ICashMovementSource.SumCollectedAsync` + categories with
  non-zero net, signature boxes for Yönetici/Denetçi) — all `SiteFinance`; `/api/reports/my-statement/{unitId}` —
  `SiteMember`, only the caller's current unit (else 404); the period starts no earlier than the earliest `MoveInDate`
  of the caller's current records for that unit (`CurrentResidentInfo.MoveInDate`), everything before is the opening
  balance (user decision); `from` after clamping > `to` → 400 `from`. If any record has no `MoveInDate`, no clamp. The "Sakin(ler)" line shows only
  the caller's own name, never co-residents (user decision 2026-12-22); the finance `unit-statement` shows all.
- Excel: header freeze + autofilter only when the document has a single table. CORS exposes `Content-Disposition`;
  the frontend "today" (`todayIso` in `shared/i18n/tr.ts`) is Turkey time UTC+3 like `SiteClock`, not browser-local.
- Statement = `LedgerService.GetUnitAsync` entries: opening = balance of the last entry before `from`, period rows, closing,
  open items as of today, `DueNow`.
- QuestPDF runs under the **Community licence** (`Settings.License` in `PdfReportRenderer`): free for companies under
  1M USD yearly revenue; the user accepted this. Fonts are embedded resources (`Reports/Fonts`, OFL) and
  `UseSystemFonts = false`, so the Debian `aspnet` image needs no font packages (verified in Docker).
- Frontend: `/raporlar` (`modules/reports`, finance roles): period + presets, account filter, `ReportCard` per report;
  `StatementButton` ("Ekstre indir", this year) on `/cari/:unitId` and on the resident `MyLedger` card;
  `shared/api/download.ts` `downloadFile` (blob, file name from `Content-Disposition`, error blob → JSON for `getErrorMessage`).
- Tests: `ReportRendererTests` (no DB) and `ReportTests` (read the Excel output with ClosedXML and compare with the screen endpoints).

## Domain notes (Turkish property management)

- **Bağımsız bölüm (Unit):** an independent unit (daire/apartment, dükkan/shop, ofis, depo, otopark).
  It has number, floor, gross/net m², **arsa payı** (land share as numerator/denominator) and room
  count ("3+1"). Unit numbers are unique per block, case-insensitive.
- Bulk creation numbering: `Sequential` (continues after the highest numeric number) or `FloorBased`
  (`101, 102…`; ground floor `Z1`; basement `B1-1`). Max 500 units per request.
- `/api/units/summary` checks land share consistency: every unit must have a share and the shares must
  sum to 1.
- Aidat (dues) will be distributed equally, by m², or by arsa payı. Keep these fields accurate.
- Site IBAN: Turkish IBAN (26 chars, mod-97 validated), stored without spaces, upper case.
- Phones (`AppUser.PhoneNumber` for members/users, `Site.Phone`): optional string, must be `(999) 999 99 99`
  (`PhoneRules` in `Shared/Validation`: `.TurkishPhone()` + `Normalize`); empty → null. Frontend uses `shared/ui/PhoneField`
  (input mask) + `phoneSchema`; forms load existing values through `formatPhone`, grids show them via `displayPhone`.
- Setting a password for someone else (user and member forms) uses `shared/ui/PasswordField` (typed by hand or "Şifre oluştur"; show/copy). Generated in the browser by `shared/ui/password.ts`.

## Roadmap

- **Phase 1:** ✅ Auth + site structure · ✅ Residents (sakinler) · ✅ Dues/accrual (aidat/tahakkuk) ·
  ✅ Collections & unit ledger (tahsilat/cari) · ✅ Expenses & cash/bank (gider, kasa/banka) ·
  ✅ Announcements (duyurular) · ✅ Dashboard (genel bakış)
- **Phase 2:** ✅ Maintenance requests (arıza/talep) · ✅ Common-area reservations · ✅ Reports (PDF/Excel) ·
  ✅ Staff/tasks (work tasks) · ✅ Document archive
- **Phase 3:** ✅ Polls · ✅ General assembly · Visitors/parcels · Meter-based cost sharing
- **Phase 4** (each needs separate work beyond the module itself): SMS/e-mail/push · Online payment · Resident mobile app

## Frontend (`frontend/`)

- Vite + React + TS + MUI (`@mui/x-data-grid`), TanStack Query, React Router, react-hook-form + zod, axios.
- Commands: `npm run dev` (port 5173, proxies `/api` to `http://localhost:5080`), `npm run build`, `npm run lint`.
- Structure: `src/app` (theme, router), `src/shared` (api client, auth, site context, layout, ui), `src/modules/<feature>` mirroring backend modules.
- axios client attaches the token; on 401 it refreshes once, else logs out. `X-Site-Id` comes from the selected site (localStorage).
- Done: Login, Dashboard (`modules/dashboard`: finance roles get `FinanceOverview` — stat cards, `MonthlyChart`
  (`@mui/x-charts` BarChart, 3/6/9/12-month toggle saved in localStorage `siteteskop.dashboard.months`), top debtors,
  recent payments + cash entries; residents get `MyLedger` from `/api/ledger/mine`; Staff sees only the structure cards;
  query keys sit under `ledger`/`cash`/`payments` so `invalidateLedger(qc)` refreshes them), Sites, Blocks (+bulk units), Units, Members (unit link + resident dialog with edit of type/move-in/move-out), Users,
  Accruals (`/tahakkuklar`, finance roles: list, create with live preview, detail + reverse), Payments (`/tahsilatlar`: list,
  create with live allocation preview, detail + reverse), Unit ledgers (`/cari` balances + summary, `/cari/:unitId` open items,
  statement, "Tahsilat al"), Treasury (`/kasa-banka` account cards + form, `/gelir-gider` entries with totals, form,
  detail + reverse, categories dialog; hooks in `modules/treasury/queries.ts`); after ledger changes call
  `invalidateLedger(qc)` (`shared/api/invalidate.ts`); Announcements (`/duyurular` for every member: cards, detail marks read,
  staff form with blocks/schedule/pin/importance/attachments, readers tab; unread badge in the nav and "Son duyurular" on the
  dashboard; hooks in `modules/announcements/queries.ts`, call `invalidateAnnouncements(qc)` after changes); Maintenance (`/talepler` list with tabs Aktif/Tümü/Bana atananlar/Açtıklarım + filters, `/talepler/:id` detail: timeline,
  composer with internal note + files, status buttons from `actions.transitions`, assignment dialog, image thumbnails,
  finance-only "Masraf" card linking Gelir-Gider expenses (reuses `CashEntryFormDialog`), categories dialog; nav badge =
  open count for staff / awaiting confirmation for residents; `MaintenanceWidget` on the dashboard; hooks in
  `modules/maintenance/queries.ts`, call `invalidateMaintenance(qc)` after changes); Reports (`/raporlar`, see "Reports" above); Work tasks (`/gorevler`, see "Work tasks" above); Documents (`/belgeler`, see "Documents" above); Polls (`/anketler`) and General assembly (`/genel-kurul`), see "Governance" above; bulk delete (checkbox selection + `BulkBar`) on Units, Blocks, Members. Role-based route guards.
  Help (`/yardim`, `/yardim/:slug`, `modules/help`): renders `kullanim_kilavuzu/*.md` (imported at build time through the
  `@kilavuz` Vite alias, `react-markdown` + `remark-gfm`), chapters filtered by the frontmatter `roller`, search, print view
  `/yardim/tumu` ("PDF olarak kaydet"), "Word olarak indir" when the docx exists (`npm run kilavuz:docx` makes it locally in
  `public/kilavuz/`, gitignored). `PageHeader`'s `help` prop adds the "?" link to a chapter/anchor (GitHub-style heading ids).
- Design: blue palette (primary `#2563EB`, navy sidebar), Inter + Plus Jakarta Sans. List filters go in `shared/ui/FilterBar` (search field gets `className="search"`),
  record lists use `shared/ui/DataList` (DataGrid from `md` up, cards below it; give it `columns` and `card(row)`, never a bare `DataGrid`), KPI cards use `StatCard`, small counters `CountTile`; filled `Chip` colors are soft tones from the theme. MUI 9 pitfalls: `Typography` needs `color="textSecondary"`
  (`"text.secondary"` is silently ignored there), and a numeric `borderRadius` in `sx` is multiplied by 12, so write `'10px'`. `PageHeader` sets the tab title. Turkish UI; enum labels in `shared/i18n/tr.ts`.
- New backend modules (dues, collections, ...) get a matching `src/modules/<feature>` folder + nav item in `AppLayout.tsx`.

## User manual (`kullanim_kilavuzu/`)

- Turkish, end-user facing (site managers, accountants, staff, admins); no API/DB/code terms. Rules for writing it are at the
  bottom of `kullanim_kilavuzu/README.md`.
- **Keep it in sync in the same change:** any user-visible feature that is added, changed or removed updates the manual.
  A new module gets a new `NN-<name>.md` file plus rows in the README's contents and module-status tables; update the
  role table in `01-baslarken.md`, `17-sik-sorulan-sorular.md` and `sozluk.md` when relevant. The FAQ stays the last numbered
  chapter: renumber it when a new module chapter is added (it has no `help=` links).
- Button/field names are written in **bold** exactly as on screen, so re-check labels in the frontend when they change.
- Every chapter starts with frontmatter `baslik` (title in the Help menu) and `roller`
  (`herkes | yonetim | finans | site-yoneticisi | sistem`), which decides who sees it in the app. Renaming a heading breaks
  `help="file#anchor"` links in `PageHeader`; grep for them. The frontend reads this folder (the one exception to
  "frontend only talks to the API"); it never reads backend files.
- `araclar/docx.sh` builds the Word version (pandoc, or Docker `pandoc/core` if not installed); `araclar/baglantilar.lua` fixes links.
- A project Stop hook (`.claude/hooks/kilavuz-hatirlat.sh`, in `.claude/settings.json`) reminds once when module code has
  uncommitted changes but the manual does not.

## Working agreements

- Don't commit secrets. Dev-only credentials live solely in `appsettings.Development.json` / `docker-compose.yml`.
- Keep `dotnet build` warning-free and `dotnet test` green before committing.
- When adding or changing endpoints, rules or conventions, update `backend/README.md` and this file.
- When a user-visible behaviour changes, update `kullanim_kilavuzu/` in the same commit.
