# Scriptorium Nova

Scriptorium Nova is a web application for worldbuilders. It keeps the entries of a fictional universe (factions, locations, characters, artifacts and events) organized in one place, lets you classify each entry by type, and lets you attach notes to every entry.

It is built with ASP.NET Core MVC and Entity Framework Core as the ASP.NET Fundamentals project at SoftUni.

## Features

- Browse entries as cards with **search by name or summary, filter by tag, status, world and type, sorting and pagination** (6 per page, filters kept while paging)
- Browse a world's tags with usage counts; select a tag to see the entries that use it
- Publish worlds and selected entries on a read-only public site; private worlds and unpublished entries stay hidden
- Expose published world data through a versioned read-only JSON API with owner-configured CORS origins
- See per-type entry counts, recent edits and a clickable tag cloud on each world dashboard
- Optionally choose an active world in the navbar; the selection is remembered and entries can still be browsed across all worlds
- See each entry's world on cards, details and delete confirmation; follow world links to browse its contents
- Create, view and edit entries, move them to trash and restore them, with explicit world selection
- Add and remove notes on an entry's details page (up to 20 notes per entry)
- Browse entry types and see which entries belong to each one
- Upload JPEG, PNG or WebP images to entries, choose one cover image and generate thumbnails; private and public file access is permission-filtered
- Define custom attributes per entry type, store validated values, view timeline dates and inspect world graphs and consistency reports
- Home page with a landing page for visitors, and entry counts and recent entries for signed-in users
- ASP.NET Core Identity registration, login, logout and account lockout
- The signed-in navbar links to the profile using the user's display name, not their login email
- A private world for each account, with world roles controlling entry and note access
- In-app invitations and owner-managed Reader/Author memberships for registered users
- World-specific entry-type management for every world owner
- An **Administration area** for the Administrator role: users and worlds
- Profile management, password changes and optional verified login-email changes via SMTP
- Audit timestamps for entries, notes and worlds
- Friendly 400, 403, 404 and error pages
- Responsive layout that works on phone screens
- Client-side and server-side validation with friendly error messages

## Theme and buttons

The shared Codex palette in `wwwroot/css/site.css` styles public, Identity, profile and Administration pages. Primary actions use brown; secondary actions use muted ink; destructive actions remain red, with green unlock and ochre lock actions. Outline, hover, active and disabled states use the same palette, including link buttons, dark-surface buttons, navigation pills and pagination. Keyboard focus has a visible contrasting outline on parchment and dark surfaces. Card actions and list headers wrap on narrow screens. Bootstrap still supplies component behavior and sizing; scoped layout CSS must not override the shared action colors.

## Roles and access

- **Global roles:** `User` (assigned at registration) and `Administrator`.
- **World roles:** `Owner`, `Author` and `Reader`, stored per world. Readers can view entries and notes; Authors and Owners can create, edit and delete entries and add or remove notes. Only Owners can edit or delete a world.
- Private controllers use `[Authorize]`, and services enforce membership and roles independently of the UI. A non-member receives a 404; insufficient permissions can result in a 403 or a 404, depending on the operation.
- Entry creation and editing require an explicit world selection. Only worlds where the user is an Author or Owner are offered, and services enforce destination permissions. Moving an entry requires write access to both worlds and selecting a destination-world type; its notes move with it.
- World details show an entry preview and a link to the full paginated list. World-scoped creation links preselect that world, and entry filters retain the world while paging.
- Entry types belong to a world. Each new world receives independent Faction, Location, Character, Artifact and Event types. Type names are unique within their world (case-insensitive), and an entry can reference only a type from its own world. Notes belong to their entry and therefore to its world. No active-world session switcher is required.
- Entry cards and details hide Edit/Delete actions from Readers. Notes remain readable, but adding and removing notes is available only to Authors and Owners. These controls use world-scoped permission flags, not authorship or the global Administrator role, and do not replace service authorization.
- Entry creation links are shown only when the relevant world is writable; global navigation and the home page offer world creation instead when no writable world exists. Direct access to the entry form remains available and explains when no writable world is available.
- At the 20-note limit, writers see a limit message instead of the add-note form; note removal remains available. Validation errors remain visible when the form is hidden.

### World members and invitations

1. Sign in as the world owner, open **Worlds**, select the world, and choose **Manage members** (`/Worlds/{worldId}/Members`).
2. Enter an existing account's login email, choose **Reader** or **Author**, and select **Send invitation**. Only one invitation per world and recipient can be pending at a time, and existing members cannot be invited again.
3. The recipient signs in and opens **Invitations** (`/Invitations`) in the navbar to accept or decline. The invitation is in-app only: no email is sent, and access is granted only after acceptance. An accepted world appears under **Worlds**.
4. From **Manage members**, the owner can revoke pending invitations, change a member between Reader and Author, remove a member, or confirm an ownership transfer to a member. Accepted, declined and revoked invitations are removed rather than retained as history.

The owner's own membership cannot be changed or removed directly. An owner may transfer the world only while they own another world; they remain an Author after transfer. An administrator who does not own the world cannot manage its members. Permission changes apply on subsequent requests. Removing a member does not delete their previously created entries or notes.

World owners can open **Activity** on their world; administrators can open the global Activity page. The latest 200 recorded actions show account and world identifiers. Invitation, membership and ownership changes; entry and world deletion and restoration; direct deletion of notes, comments, relationships and their types; publishing settings; entry publication and revision restoration; self-service password and confirmed email changes; administrator password recovery; and administrator lock, unlock and role changes are recorded atomically with the action. Account-change records contain neither credentials nor email addresses. Earlier actions are not backfilled, and coverage of other sensitive actions is incomplete. Records for trashed worlds remain visible to administrators.

The `20261218115830_AddActivityLog`, `20261218121356_AddEntryTrash` and `20261218122745_AddWorldTrash` migrations have been applied to the configured LocalDB database after a verified backup. Back up and verify other target databases before applying migrations or restarting the application, which automatically applies pending migrations at startup.

### Entry trash

Authors and owners can delete an entry and open **Entry trash** from its world to restore it. Deletion immediately unpublishes it and hides it and its notes, comments, revisions, tags and relationships from normal private and public reads. Restoration brings these records back but leaves the entry unpublished. Deletion and restoration are recorded in the activity log.

Trash has no automatic expiry or purge: entries and worlds are retained until restored, with no permanent-delete interface. Entry names remain reserved within their world and type; related entry and relationship types cannot be deleted while retained entries or relationships use them. Restore and reassign entries or remove their relationships first.

### World trash

Owners can move a world to trash if they own another active world. Administrators can do the same, but cannot trash an owner's last active world. The owner can restore it from **World trash** on the Worlds page. Members, invitations, entries (including entry trash), and all dependent content are retained but hidden until restoration. Trashed world slugs remain reserved. A restored world is Private and its old unlisted share link is revoked; entries previously marked published remain marked, so republishing the world can expose them again. Deletion and restoration are recorded in the activity log.

## Public site and read-only API

Worlds are private by default. An owner can change visibility on the world's **Edit** page. Public worlds appear in the gallery at `/public` and are available at `/public/worlds/{slug}`. Slugs are generated once, are globally unique, and stay stable if the world name changes. An owner can publish individual entries; entry status does not affect public visibility. Unpublished entries, their tags, relationships and cross-links are excluded from public output.

Unlisted worlds do not appear in the gallery. Their owner-only share URL contains a random token; the token is required for public pages and API requests, and token-bearing responses use `noindex`. Keep the URL private. Setting a world back to Private or Public revokes its unlisted token. Public pages and API responses use `no-store` to avoid serving stale content after visibility or publication changes; it cannot erase content already saved by readers or caches.

The JSON API is read-only and versioned under `/api/v1/public/worlds/{slug}`. It includes the world, paged entries (search, type and tag filters), individual entries, tags and relationships. The API returns DTOs only. API documentation is available at `/openapi/v1.json`. Owners can list exact HTTP or HTTPS origins, one per line, on the world edit form; only those origins receive CORS response headers for that world's API. No credentials are sent through CORS.

Before deploying this code, review and apply the `20261218092128_AddPublicPublishing` EF migration. It backfills globally unique `world-{Id}` slugs before creating the unique index and keeps existing worlds private and entries unpublished. Back up the database and verify the target connection before applying it. The application also applies pending migrations at startup.

## User profile

Signed-in users can open their profile from the navbar at `/Profile`; the link displays their profile display name instead of their login email. They can update their own display name (2-40 characters after trimming); validation and Identity update errors are shown without losing the submitted name. World owner labels use the updated name on the next request; existing world names are not renamed. Global roles remain read-only. Profile forms can modify only the signed-in account.

Select **Change password** to open `/Profile/Password`. The current password and matching new-password confirmation are required. The new password must satisfy Identity policy (8-100 characters, including a digit and both lowercase and uppercase letters). Passwords are not trimmed or echoed back on validation failures. Success refreshes the current sign-in while preserving its persistence setting; other sessions are invalidated at their next security-stamp check, within about a minute. Existing admin passwords are not reset on startup.

After the user-session migration is deployed, existing cookies without a session identifier require signing in again. Logout revokes only the current session in the shared database, including copies of its cookie. All application instances must share the same database and ASP.NET Core Data Protection keys and application name; protect the shared keys. Session rows remain until logout or account deletion, including rows for expired cookies.

### Verified login-email changes (optional local SMTP)

Email changes are disabled until SMTP delivery is configured. Select **Change login email** at `/Profile/Email`, enter your current password and the new address, then open the delivered link while signed in to the same account and confirm. Merely opening the link does not change anything. Confirmation updates both email and login name atomically and marks the new email verified. The link expires after one day and becomes unusable after a successful change or a password reset/change. Invalid links, duplicate addresses and delivery errors are displayed; the original login stays usable until confirmation. Requests are limited to three per account per ten minutes (HTTP 429 when exceeded); counters reset when the app restarts. The current session is refreshed; other sessions expire at their next stamp check.

For local testing, run a local SMTP mail catcher such as Mailpit separately (SMTP typically on port 1025 and inbox on port 8025). It captures messages locally, rather than delivering to external inboxes. From the repository root, configure user-secrets:

```powershell
dotnet user-secrets set --project Scriptorium_Nova.Web "Email:Smtp:Enabled" "true"
dotnet user-secrets set --project Scriptorium_Nova.Web "Email:Smtp:Host" "localhost"
dotnet user-secrets set --project Scriptorium_Nova.Web "Email:Smtp:Port" "1025"
dotnet user-secrets set --project Scriptorium_Nova.Web "Email:Smtp:EnableSsl" "false"
dotnet user-secrets set --project Scriptorium_Nova.Web "Email:Smtp:FromAddress" "noreply@scriptorium.local"
dotnet user-secrets set --project Scriptorium_Nova.Web "Email:Smtp:PublicBaseUrl" "https://localhost:YOUR_APP_PORT"
```

Replace `YOUR_APP_PORT` with the app's actual HTTPS port and restart in Development. For a real SMTP server, use its host/port, enable STARTTLS (`EnableSsl=true`, usually port 587), and store `Email:Smtp:UserName` and `Email:Smtp:Password` in user-secrets or the deployment secret store. Implicit TLS on port 465 is not supported by this sender. Plain SMTP and HTTP confirmation URLs are allowed only on loopback in Development. Enabled but invalid settings fail startup; disabled SMTP leaves the rest of the app working normally. Confirmation links use `PublicBaseUrl`, never the request Host header; protect token-bearing URLs from request/access logs. No registration-email confirmation requirement is introduced by this feature.

If a seeded administrator changes their email, update `Seed:AdminEmail` to the new address (or disable admin seeding by removing its keys) before the next restart, otherwise the old configured address will be seeded as another account.

## World entry-type management

On an owned world's details page, select **Manage entry types** to open `/Worlds/{worldId}/EntryTypes`. Any world owner can create, edit or delete that world's types without the Administrator role. Authors and Readers cannot manage types, and administrator status alone does not grant ownership.

- Every form is tied to the world in its URL; a type cannot be moved to another world by editing it.
- Names are unique within the world, ignoring case. Identical names in different worlds are allowed.
- A type used by entries cannot be deleted. Reassign or delete those entries first; the confirmation page links to them.
- An empty type list offers creation; deleted defaults are not automatically restored on startup.
- The former `/Admin/EntryTypes` editor has been removed. Use the world details page instead.

## Administration area

Available at `/Admin` to users in the `Administrator` role (an "Admin" link appears in the navbar):

- **Dashboard:** counts of users, worlds, entries and entry types.
- **Users:** lock and unlock accounts, grant or remove the Administrator role. An administrator cannot lock themselves or remove their own role.
- **Entry types:** the dashboard shows the total count. Management is available from each owned world's details page, not from the Administration area.
- **Worlds:** list all worlds and delete them. A user's only world cannot be deleted.

Role and lock changes take effect for signed-in users within about a minute.

## Technologies

- .NET 10 (`net10.0`), ASP.NET Core MVC and Razor Pages
- Entity Framework Core 10 (code first, migrations) with SQL Server
- ASP.NET Core Identity, including custom `ApplicationUser`, `User` and `Administrator` roles
- ASP.NET Core OpenAPI for the versioned public JSON API
- SkiaSharp for signature-checked image re-encoding and thumbnails
- xUnit, NSubstitute and SQLite-backed test infrastructure; Playwright and SQL Server LocalDB for browser tests
- Razor views with a shared layout, partial views and sections
- Bootstrap 5, plus a custom theme in `wwwroot/css/site.css`
- jQuery Validation and Unobtrusive Validation for client-side checks

## Architecture

The solution is one web project, organized by responsibility:

```
Scriptorium_Nova.Web/
  Areas/Admin/     MVC Administration area (dashboard, user and world controllers/views)
  Areas/Identity/  Registration, login and ASP.NET Core Identity Razor Pages (not an MVC area)
  Areas/Public/    Anonymous read-only world gallery and published entry pages
  Common/          Validation constants, role names, paging types, service result and exception filter
  Controllers/     Home, Entries, EntryMedia, PublicWorlds, PublicApi, EntryTypes, WorldEntryTypes, Notes,
                    Worlds, WorldMembers, WorldInvitations, Profile and ProfileEmail
  Data/            Identity DbContext, entity models, fluent configurations, seeding
  Migrations/      EF Core migrations
  Services/        Service interfaces and implementations for domain, profile/email and administration
  ViewComponents/  Shared navigation components
  ViewModels/      View models, grouped by feature
  Views/           Razor views and shared partials

ScriptoriumNova.Tests/
  Common/          Paging helper tests
  Controllers/     Controller and authorization tests
  Data/            Identity, audit and seeding tests
  Filters/         Exception filter tests
  Security/        View encoding guard and hostile-input tests
  Services/        Entry, entry-type, note, world-access, profile/email and admin service tests
  ViewModels/      Pager and index view model tests
  Views/           Rendered Razor view and navigation tests
  Infrastructure/  SQLite test database, Identity host and Razor view renderer

ScriptoriumNova.BrowserTests/  Playwright journeys and isolated LocalDB test host
```

- **Entities:** `EntryType`, `Entry`, `EntryMedia`, `RelationshipType`, `Relationship`, `Tag`, `EntryTag`, `Note`, `World`, `WorldMember`, `WorldInvitation` and `ApplicationUser`. Entries have a Draft, Canon or Retconned status (Draft by default); owners can publish entries independently of status. Worlds have Private, Unlisted or Public visibility (Private by default), a stable unique slug, an unlisted share token, and allowed API origins. Relationship types belong to a world, may define inverse names and optional allowed entry types, and are managed by the owner. Tags are world-scoped, normalized case-insensitively, and assigned through an explicit join; authors can set up to 10 on each entry. Entry and entry-type names have persisted normalized columns for case-insensitive database uniqueness. Entries and notes record their creator/author. Auditable entities store UTC `CreatedOn` and `ModifiedOn` values.
- **Identity and worlds:** `ApplicationUser` extends `IdentityUser` with a display name. New accounts receive the `User` role and an owned personal world. World memberships use `Reader`, `Author` and `Owner` roles. The optional seeded administrator gets an owned world too.
- **Services and dependency injection:** entry, entry-type, note, world-access, membership, world, navigation, publishing, profile, profile-email and administration services are registered with `AddScoped`. The single `IPublishingService` gates anonymous site and API output and filters unpublished entries and references. Navigation reuses a user's membership list within a request. Controllers depend on service interfaces rather than the `DbContext`.
- **View models:** MVC views use view models rather than binding database entities.
- **Access and delete behavior:** entry and note queries are limited to worlds the current user belongs to; role checks are enforced in services. Deleting an entry cascades to its notes; entry types cannot be deleted while entries use them (restrict). All world owners manage entry types from their world details page; administrator status alone does not permit changes to someone else's world types.
- **Validation:**
  - Data annotations with shared length limits from the `EntityValidation` constants class
  - A custom `MustContainLetter` attribute with server-side and client-side validation
  - Service-layer checks for selected entry types, per-world/type entry-name uniqueness, and a maximum of 20 notes per entry
  - A unique database index on `(WorldId, EntryTypeId, NameNormalized)`
  - A unique invitation index on `(WorldId, RecipientId)` and a database constraint limiting invitation roles to Reader and Author
  - The note limit is enforced by the note service before saving

## Data model

```mermaid
erDiagram
    ApplicationUser ||--o{ World : owns
    ApplicationUser ||--o{ WorldMember : "is a member"
    ApplicationUser ||--o{ WorldInvitation : receives
    ApplicationUser ||--o{ Entry : creates
    ApplicationUser ||--o{ Note : writes
    World ||--o{ WorldMember : has
    World ||--o{ WorldInvitation : has
    World ||--o{ EntryType : defines
    World ||--o{ Entry : contains
    EntryType ||--o{ Entry : classifies
    Entry ||--o{ Note : has

    ApplicationUser {
        string Id PK
        string Email
        string DisplayName
    }
    World {
        int Id PK
        string Name
        string Slug UK
        int Visibility
        string ShareToken
        string AllowedOrigins
        string Description
        string OwnerId FK
        datetime CreatedOn
        datetime ModifiedOn
    }
    WorldMember {
        int WorldId PK, FK
        string UserId PK, FK
        int Role
        datetime AddedOn
    }
    WorldInvitation {
        int Id PK
        int WorldId FK
        string RecipientId FK
        int Role
        datetime CreatedOn
    }
    EntryType {
        int Id PK
        int WorldId FK
        string Name
        string Description
    }
    Entry {
        int Id PK
        string Name
        string Summary
        string Details
        bool IsPublished
        int EntryTypeId FK
        int WorldId FK
        string CreatedById FK
        datetime CreatedOn
        datetime ModifiedOn
    }
    Note {
        int Id PK
        string Title
        string Text
        int EntryId FK
        string AuthorId FK
        datetime CreatedOn
        datetime ModifiedOn
    }
```

All foreign keys that point to users use `Restrict`, so users are locked rather than deleted. Deleting a world cascades to its invitations, members, entries and notes. Deleting an entry type is blocked while entries use it.

## Getting started

### Prerequisites

- [.NET SDK 10 or newer](https://dotnet.microsoft.com/download) (`global.json` pins 10.0.100 and rolls forward to a newer SDK)
- SQL Server LocalDB (installed with the Visual Studio ".NET desktop" or "ASP.NET and web development" workloads), or any other SQL Server instance
- The repository's local .NET tools (restored as part of setup)

### Run the project

1. Clone the repository:

   ```
   git clone https://github.com/Brankovanov/scriptorium_nova.git
   cd scriptorium_nova
   ```

2. Restore the dependencies:

   ```
   dotnet restore
   ```

3. Restore the local tools (Entity Framework CLI and the coverage report generator):

   ```
   dotnet tool restore
   ```

4. Create the database by applying the migrations:

   ```
   dotnet ef database update --project Scriptorium_Nova.Web
   ```

5. Start the application:

   ```
   dotnet run --project Scriptorium_Nova.Web
   ```

6. Open the address printed in the console. With the default launch profile it is `http://localhost:5137` (or `https://localhost:7041` when you use the `https` profile).

The application applies pending migrations on startup, so step 4 is a safe way to create the database in advance rather than a requirement. Back up an existing database before upgrading; the `AddWorldInvitations` migration creates the invitation table and its constraints. In Development, demo data is added only when `Seed:DemoUsers` is true; see [Seed data and demo accounts](#seed-data-and-demo-accounts).

## Configuration

The application needs one setting, the connection string named `DefaultConnection`, in `Scriptorium_Nova.Web/appsettings.json`:

```json
"ConnectionStrings": {
  "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=ScriptoriumNova;Trusted_Connection=True;TrustServerCertificate=True;"
}
```

The default value uses SQL Server LocalDB with Windows authentication, so no username or password is needed for local testing. To use another SQL Server instance, change the value in `appsettings.json`, or override it with an environment variable without editing any file:

```
# PowerShell
$env:ConnectionStrings__DefaultConnection = "Server=localhost;Database=ScriptoriumNova;User Id=...;Password=...;TrustServerCertificate=True;"
```

No other environment variables or credentials are required for the application to run, but the optional administrator account is not created until both seed keys are supplied.

## Identity administrator setup

The `IdentitySeeder` creates the `User` and `Administrator` roles. It also creates an administrator account only when both `Seed:AdminEmail` and `Seed:AdminPassword` are configured in user-secrets:

```powershell
cd Scriptorium_Nova.Web
dotnet user-secrets set "Seed:AdminEmail" "admin@example.com"
dotnet user-secrets set "Seed:AdminPassword" "A-strong-admin-password-123"
```

The password must satisfy the configured Identity rules: at least 8 characters, including a digit and both lowercase and uppercase characters. The seeded account receives both roles and is marked as email-confirmed. Normal startup uses the configured password only to create a missing account; it never replaces an existing password, including one changed through the profile page. Administrator credentials should be kept in user-secrets or a deployment secret store, never in `appsettings.json` or source control.

### Explicit administrator password recovery

To reset an existing administrator's password, set `Seed:AdminEmail` to that account and `Seed:AdminPassword` to the desired new password, then run this one-off command from the repository root:

```powershell
dotnet run --project Scriptorium_Nova.Web\Scriptorium_Nova.Web.csproj -- --recover-admin-password
```

The command uses the project's launch-profile environment (Development for local user-secrets). In deployment, use the appropriate environment and secret store. It resets only an existing account already in the Administrator role and exits without starting the web server, applying migrations or seeding data. The activity-log migration must already be applied; if logging fails, recovery rolls back. The global activity record identifies the actor as `system:admin-password-recovery` and the target account, not the operating-system operator. Missing configuration, a missing/non-administrator account, or a rejected password fails the command. It does not unlock the account or change its email, roles or profile. Password recovery changes the security stamp, invalidating existing sessions at their next stamp check (within about a minute). Clear the recovery password from the secret store afterward if it is no longer needed; normal restarts will not reapply it.

## Seed data and demo accounts

- **Entry types:** Faction, Location, Character, Artifact and Event are created together with each new world (normal creation, registration and identity seeding). Defaults are not restored on startup after an owner edits or deletes them. Demo entries resolve types within their target world by normalized name rather than fixed database IDs. If a required type has been renamed or deleted, demo entry seeding logs a warning and leaves existing customization untouched.
- **World-owned type migration:** existing shared types, including custom names and descriptions, are copied into each existing world and entries are remapped without changing entries or notes. Back up the database before restarting to apply this migration. Downgrading requires restoring the backup: world-specific customizations cannot be merged safely into a global type list.
- **Roles and administrator:** on every startup `User` and `Administrator` are ensured. The administrator account is created only when `Seed:AdminEmail` and `Seed:AdminPassword` are set in user-secrets. Existing passwords are preserved; resetting one requires the explicit recovery command above.
- **Personal worlds:** every account gets an owned world, created at registration, and by the seeder for existing accounts.
- **Demo data (Development only):** when `Seed:DemoUsers` is true (set in `appsettings.Development.json`), the account `owner@scriptorium.demo` with password `Demo-Passw0rd!` is ensured. On each startup, if the database contains no entries, sample entries and notes are added to its world. Deleting all entries can therefore cause the demo data to be seeded again. This is a public demo credential and is never seeded outside Development.
- New accounts you register start with an empty world.

## Delivery and operations

The GitHub Actions workflow in `.github/workflows/ci.yml` restores, builds in Release and runs the default test project on Windows. Browser journeys remain a separate environment-dependent step because they require LocalDB and Chromium.

For Azure App Service deployment:

1. Create an Azure SQL database and use an App Setting named `ConnectionStrings__DefaultConnection` containing its SQL connection string.
2. Back up the database, review pending EF migrations and apply them in an explicit deployment step rather than relying on application startup in production. A typical command is `dotnet ef database update --project Scriptorium_Nova.Web --startup-project Scriptorium_Nova.Web --connection "$CONNECTION_STRING"`.
3. Store SMTP, administrator recovery and other secrets in App Service configuration or Azure Key Vault; never in source control or `appsettings.json`.
4. Enable App Service HTTPS-only and keep HSTS behavior enabled outside Development.
5. Store media in a persistent volume or replace `EntryMediaStorage` with Azure Blob Storage before scale-out; the current implementation uses local `App_Data/EntryMedia` storage and is not a shared-object store.
6. For multiple instances, share one SQL Server database and ASP.NET Core Data Protection keys and application name. Persist and protect Data Protection keys; session revocation and live collaboration depend on the shared database.
7. Monitor `/health` with Azure health probes or Application Insights availability tests. Public routes and API routes are fixed-window rate-limited by remote IP; reverse proxies must preserve or forward the real client address appropriately.

The app also emits ASP.NET Core structured request and application logs. Configure log levels through `Logging__LogLevel__*` environment variables or Azure App Service diagnostics. The current in-app logger does not require an external logging package.

## Security

- Global antiforgery validation on every POST; a failed token shows the 400 page.
- Only view models are bound; no entity binding.
- Razor encodes all output, and a test fails the build if any view uses `Html.Raw`. Hostile text such as `<script>` is stored as typed and displayed as text.
- Application queries use Entity Framework Core; migrations include SQL for data transformations.
- Identity password policy and lockout (5 attempts, 10 minutes). Secrets live in user-secrets.
- Authorization is enforced in services as well as on controllers.

## Testing

Run the unit, service, controller, view and migration tests from the repository root:

```powershell
dotnet test
```

The suite contained 406 passing tests on 4 December 2026. Tests use xUnit, NSubstitute and an in-memory SQLite database. `dotnet test` skips SQL Server LocalDB migration tests, so the default suite needs no database setup. To opt in to those tests, set the environment variable and filter by category:

```powershell
$env:SCRIPTORIUM_NOVA_RUN_SQLSERVER_TESTS = "true"
dotnet test --filter "Category=SqlServer"
Remove-Item Env:SCRIPTORIUM_NOVA_RUN_SQLSERVER_TESTS
```

The LocalDB tests use disposable, uniquely named databases (never the application database). Tests cover membership and invitation permissions, entries, notes, worlds, profiles, administration, authorization, validation and rendered views.

### Browser tests

The separate Playwright project requires Windows SQL Server LocalDB, permission to create and drop a database, and Chromium's headless shell. From the repository root:

```powershell
dotnet build ScriptoriumNova.BrowserTests\ScriptoriumNova.BrowserTests.csproj -c Release
.\ScriptoriumNova.BrowserTests\bin\Release\net10.0\playwright.ps1 install chromium --only-shell
dotnet test ScriptoriumNova.BrowserTests\ScriptoriumNova.BrowserTests.csproj -c Release --no-build
```

The tests start their own applications on loopback ports and apply migrations to uniquely named `ScriptoriumNova_BrowserTest_*` LocalDB databases, which they drop during cleanup. They do not use the development database or seed demo/admin users. Chromium journeys cover collaboration and permissions, plus public publishing, anonymous access, unpublished-entry filtering, visibility changes and cross-origin API access. Failed collaboration journeys write Playwright traces to `TestResults/browser`; these may contain test data. The browser project is run separately from `dotnet test` on the solution. The Windows CI workflow builds and runs the unit/integration suite but does not execute browser tests because LocalDB and Playwright browser setup are environment-dependent.


### Coverage

The script deletes the repository-root `TestResults` and `coverage-report` directories before generating fresh results. Save any results or browser traces you want to keep before running it.

```powershell
.\scripts\coverage.ps1
```

Measured on 4 December 2026 in Release using the 406-test suite above (migrations, scaffolded Identity pages and `Program.cs` excluded; browser tests excluded):

| Scope | Line coverage |
|---|---:|
| Service layer (`Scriptorium_Nova.Web.Services.*`) | 91.8% |
| Whole application | 86.5% |

The 18 December 2026 Release run (546 passed, one opt-in SQL Server test skipped) measured 95.8% service-layer and 85.4% whole-application line coverage with the same exclusions. The service layer remains above the recorded 91.8% baseline and the assignment's 65% business-logic target. Rerun the script after code changes to refresh the reports; its default Debug configuration may produce different figures. Open `coverage-report/services/index.html` for per-class service coverage.

## Browser support

Checked at phone (375 px), tablet (768 px) and desktop (1280 px) widths.

| Browser | Result |
|---|---|
| Chrome | OK |
| Edge | OK |
| Firefox | OK |

## Known limitations

- There is no persistent active-world switcher; users select a world when creating or editing an entry and can filter entries by world.
- Invitations are in-app only, require an existing account and do not send email notifications. An owner can transfer a world to an existing member after confirmation, provided they own another world; the former owner remains an author. Activity logging does not yet cover every sensitive action.
- Notes and comments are plain text; entry details support sanitized Markdown and same-world cross-links. World members can comment; comment authors and world owners can delete comments.
- Public publishing requires applying the world visibility, slug, CORS origin and entry publication migration before rollout.
- Entry and world trash have no automatic expiry or permanent purge interface; records remain stored until restored.
- Entry creation and edits record revision snapshots with optional change notes; authors can review history, compare a snapshot with the current entry, and restore a snapshot as a new revision. History and restore require author access to the entry's current world and every revision's recorded world. Concurrent edits are rejected with a reload-and-reapply prompt rather than overwriting newer content. Revisions remain in trash with their entries. Back up and verify the application database before applying pending migrations or restarting the app, which applies them automatically.
- The Notifications page lists invitation events and comments for signed-in recipients, with mark-as-read controls. Comment notifications disappear when the recipient loses world access or the entry is trashed. Earlier events are not backfilled and notifications are not emailed. Migration `20261218130755_AddNotifications` has been applied to the configured LocalDB database after a verified backup. Back up and verify other targets before applying migrations or restarting, since startup applies pending migrations automatically.
- Entry pages receive live comment and edit updates through SignalR without navigating away. Update signals contain no entry data; the browser fetches an authorized, uncached fragment and keeps unsent form values. Live updates pause on server-side validation errors. The service checks each hub connection's session and account, and checks world membership and entry access in a serializable transaction before sending. Logout, lockout, membership removal, world trash and entry moves or trash stop subsequent deliveries. Each instance also reconciles its local world groups with the shared database to evict connections affected by changes on other instances. Polling is approximately once per second; delays are possible under load, and delivery failures are logged and disconnect the affected connection. This design adds database load per active connection.
- Multi-instance deployments must use the same SQL Server database and shared ASP.NET Core Data Protection keys and application name; SignalR connections remain attached to their own instance. Session records are stored in the database; existing cookies without a session identifier require users to sign in again. Expired session records are not automatically purged. Migration `20261218141940_AddUserSessions` has been applied to the configured LocalDB database after a verified backup. Back up and verify other targets before applying migrations or restarting, since startup applies pending migrations automatically. The vendored SignalR browser client can be refreshed with `npm ci` followed by `npm run vendor:signalr` in `Scriptorium_Nova.Web`.
- Automated browser coverage currently targets Chromium and requires LocalDB; CI currently runs only the unit/integration suite and not browser journeys.
- Entry media is stored on local disk under `App_Data/EntryMedia` outside the web root. JPEG, PNG and WebP uploads are accepted up to 10 MB, re-encoded to strip metadata and resized to thumbnails. Private file routes enforce world membership and public routes re-check publication and visibility. Migration `20261219114120_AddEntryMedia` has been applied to the configured development LocalDB database and remains pending for review on every deployment target. Migration `20261219134411_AddCustomAttributesAndTimeline` has also been applied to configured development LocalDB.
- Custom attributes support text, invariant decimal numbers, ISO dates, exact choices and same-world entry references. Attribute definitions are owned by entry types. Timeline fields are optional era/year/month/day integers. Graph and consistency reports are authorized world reads; public output includes published-entry attributes and timeline values.

## Possible future features

- Persistent active-world selection
- Parent and child relations between entries
- Images and rich text for entries
- Many-to-many tags
