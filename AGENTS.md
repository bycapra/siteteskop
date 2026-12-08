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
| `frontend/`  | Not created yet. Planned: Vite + React + TypeScript + MUI    |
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
dotnet tool restore                           # installs local dotnet-ef (10.0.15)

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
      Security/                ICurrentUser, AppClaims, Policies + SiteRoleHandler
      Persistence/             AppDbContext (single context), IDataSeeder
      Errors/                  AppException family, GlobalExceptionHandler (ProblemDetails)
      Web/                     ValidationFilter / .Validate<T>(), PagedResult, PageQuery
      Modules/                 IModule, ModuleCatalog
    Modules/
      Identity/                auth, tokens, users, site memberships
      Sites/                   sites, blocks, units (bağımsız bölüm)
  tests/Siteteskop.IntegrationTests/
```

Each module is a class library with `Domain/ Application/ Infrastructure/ Endpoints/` folders and a
`<Name>Module : IModule` class that registers services (`AddServices`) and Minimal API endpoints
(`MapEndpoints`). Modules reference **only `Siteteskop.Shared`, never each other.** Cross-module needs go
through interfaces declared in Shared and implemented by the owning module (examples:
`ISiteMembershipResolver` is implemented by Identity, `ISiteDirectory` by Sites).

### Adding a module

1. `src/Modules/<Name>/Siteteskop.Modules.<Name>.csproj` (class library, `FrameworkReference Microsoft.AspNetCore.App`, reference Shared). Add it to the `.sln` and reference it from the Api project.
2. Implement `<Name>Module : IModule`. Register validators with
   `services.AddValidatorsFromAssembly(..., includeInternalTypes: true)`.
3. Put EF mappings in `IEntityTypeConfiguration<T>` classes inside the module (scanned automatically).
4. Add `new <Name>Module()` to the `modules` array at the top of `Program.cs`.
5. Create a migration, write integration tests, update `backend/README.md` and this file.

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
- Money/financial modules (upcoming): records must be immutable ledger entries; corrections are
  reversing entries, never edits or deletes.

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
`Cors:AllowedOrigins` (dev: `http://localhost:5173`), `RateLimiting:AuthPermitPerMinute`, `Serilog`.

### Packages

- Central Package Management: add `<PackageReference Include="X" />` **without a version** in the csproj
  and put the version in `backend/Directory.Packages.props`.
- Stay on **.NET 10**. NuGet already offers 11.x packages that do not support net10.0, so pin 10.x
  versions explicitly. Microsoft packages are pinned to `10.0.15` (10.0.16 was published with missing
  dependencies); Npgsql EF `10.0.4`, EFCore.NamingConventions `10.0.1`, Serilog.AspNetCore `10.0.0`.

## Testing

- `tests/Siteteskop.IntegrationTests`: xUnit + `WebApplicationFactory<Program>` + Testcontainers
  PostgreSQL. One container is shared through `ApiFixture` (`[Collection(ApiCollection.Name)]`).
- Test settings are injected with `UseSetting(...)` (not `ConfigureAppConfiguration`), because
  `Program.cs` reads configuration before `Build()`.
- Tests must not depend on each other: each test creates its own site(s) via `TestData` helpers
  (`CreateSiteWithBlockAsync`, `CreateMemberAsync`, `CreateUnitAsync`).
- Prefer end-to-end HTTP tests that cover authorization and tenant isolation, not only the happy path.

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

## Roadmap

- **Phase 1:** ✅ Auth + site structure · Residents (sakinler) · Dues/accrual (aidat/tahakkuk) ·
  Collections & unit ledger (tahsilat/cari) · Expenses & cash/bank (gider, kasa/banka) ·
  Announcements · Dashboard
- **Phase 2:** Maintenance requests (arıza/talep) · Common-area reservations · Staff/tasks ·
  Document archive · Reports (PDF/Excel)
- **Phase 3:** Online payment · SMS/e-mail/push · Polls & general assembly · Visitors/parcels ·
  Meter-based cost sharing · Resident mobile app

## Frontend plan (next step, not started)

- `frontend/`: Vite + React + TypeScript + **MUI** (`@mui/x-data-grid`, `@mui/x-date-pickers` with dayjs `tr` locale).
- TanStack Query for server state, React Router, react-hook-form + zod, axios.
- axios interceptor: attach the access token. On 401, try `/api/auth/refresh` once, otherwise go to login.
  Attach `X-Site-Id` from the selected site (persisted in localStorage).
- Layout: responsive side menu and top bar with a **site selector**. Members get `memberships` from
  `/api/auth/me`; SuperAdmin gets the list from `GET /api/sites`.
- Structure: `src/app` (router, theme, providers), `src/shared` (api client, auth context, layout,
  ProtectedRoute), `src/modules/<feature>` mirroring backend modules.
- First pages: Login · Sites (SuperAdmin) · Site detail → Blocks → Units (DataGrid, add/edit dialog,
  bulk create) · Users & memberships.
- API base URL from `VITE_API_URL`. In development, use the Vite proxy to `http://localhost:5080`.
- Turkish UI texts kept in one place (ready for i18n later). Role-based route guards.

## Working agreements

- Don't commit secrets. Dev-only credentials live solely in `appsettings.Development.json` / `docker-compose.yml`.
- Keep `dotnet build` warning-free and `dotnet test` green before committing.
- When adding or changing endpoints, rules or conventions, update `backend/README.md` and this file.
