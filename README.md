# Scriptorium Nova

Scriptorium Nova is a web application for worldbuilders. It keeps the entries of a fictional universe (factions, locations, characters, artifacts and events) organized in one place, lets you classify each entry by type, and lets you attach notes to every entry.

It is built with ASP.NET Core MVC and Entity Framework Core as the ASP.NET Fundamentals project at SoftUni.

## Features

- Browse all entries as cards, search them by name and filter them by type
- Create, view, edit and delete entries (full CRUD)
- Add and remove notes on an entry's details page (up to 20 notes per entry)
- Browse entry types and see which entries belong to each one
- Home page with entry counts per type and the most recently added entries
- ASP.NET Core Identity registration, login, logout and account lockout
- A private world for each account, with world membership roles controlling entry and note access
- Audit timestamps for entries, notes and worlds
- Friendly error, 404 and 403 pages
- Responsive layout that works on phone screens
- Client-side and server-side validation with friendly error messages

Entry and note services enforce membership and role checks, and authenticated MVC controllers also use `[Authorize]`. Readers can view; Authors and Owners can create, edit and delete. New entries are assigned to the user's first writable world (preferring their owned world); there is not yet an active-world switcher, and entry/note routes and service methods do not yet take an explicit `worldId`.

## Advanced plan status (30 Nov 2026)

Audited on branch `advanced_main`. Status reflects repository code and history, not planned work.

| Plan area | Status | Verified state / remaining work |
|---|---|---|
| Baseline counts | Met | 6 application entity types, 5 MVC controllers and 26 MVC views. Identity is Razor Pages; there is no MVC Admin area yet. |
| Stage 1: identity and worlds | Partial | Identity registration, roles, world/member models, world CRUD, membership checks, UTC audit fields, migrations, and SQLite service tests exist. Still needed: world-scoped entry/note routes and explicit `worldId` service parameters, a world switcher, and full Stage 1 verification. |
| Stage 2: roles, comments, Admin | Partial | Reader/Author/Owner access checks exist in services, including 404 for non-members and 403 for insufficient roles. Member management, comments, and the MVC Admin area/tools are not implemented. |
| Stage 3: relationships, tags, search, paging | Not started | Status, relationships, tags, query model, pagination, and dashboard described in the plan are absent. Current entry search is name-only and unpaged. |
| Stage 4: content safety and hardening | Partial | Central domain-exception filtering, 403/404/500 handling, validation attribute, database constraints, and seed data exist. Markdown sanitization/cross-links, concurrency handling, hostile-input tests, and a distinct 400 page are outstanding. |
| Stage 5: tests, docs, submission | In progress | Release build succeeds with zero warnings; all 66 tests pass. Coverage percentage, controller/helper test breadth, browser/device checks, clean-clone verification, screenshots/video, and final submission checks are not yet verified. |
| Git history requirement | Partial | There are 39 commits beyond the merge-base with `main`, across 5 distinct dates. The 30-commit target is met, but the 7-day target is short by 2 dates. Keep commit dates honest. |
| Growth roadmap and bonuses | Not started | No publishing/API, SignalR, Azure deployment, or demo video has been verified. |

The immediate baseline gaps are explicit world scoping, the remaining Stage 2 surfaces, then the Stage 3 requirements. The roadmap after Stage 5 remains deferred. No coverage report or browser/clean-clone run was performed for this status update.

## Technologies

- .NET 10 (`net10.0`) with the pinned .NET SDK 11.0.100, ASP.NET Core MVC and Razor Pages
- Entity Framework Core 10 (code first, migrations) with SQL Server
- ASP.NET Core Identity, including custom `ApplicationUser`, `User` and `Administrator` roles
- xUnit, NSubstitute and SQLite-backed test infrastructure
- Razor views with a shared layout, partial views and sections
- Bootstrap 5, plus a custom theme in `wwwroot/css/site.css`
- jQuery Validation and Unobtrusive Validation for client-side checks

## Architecture

The solution is one web project, organized by responsibility:

```
Scriptorium_Nova.Web/
  Areas/Identity/  Registration and ASP.NET Core Identity Razor Pages (not an MVC area)
  Common/          Validation constants, role names and exception/filter helpers
  Controllers/     Home, Entries, EntryTypes, Notes, Worlds
  Data/            Identity DbContext, entity models, fluent configurations, seeding
  Migrations/      EF Core migrations
  Services/        Service interfaces and implementations
  ViewModels/      View models, grouped by feature
  Views/           Razor views and shared partials

ScriptoriumNova.Tests/
  Controllers/     Controller behavior tests
  Data/            Identity, audit and database seeding tests
  Filters/         Exception filter tests
  Services/        Entry, entry-type and note service tests
  Infrastructure/  Reusable in-memory SQLite test database
```

- **Entities:** `EntryType`, `Entry`, `Note`, `World`, `WorldMember` and `ApplicationUser`. Entries and notes record their creator/author. Auditable entities store UTC `CreatedOn` and `ModifiedOn` values.
- **Identity and worlds:** `ApplicationUser` extends `IdentityUser` with a display name. New accounts receive the `User` role and an owned personal world. World memberships use `Reader`, `Author` and `Owner` roles. The optional seeded administrator gets an owned world too.
- **Services and dependency injection:** entry, entry-type, note, world-access and world services are registered with `AddScoped`. Controllers depend on service interfaces rather than the `DbContext`.
- **View models:** MVC views use view models rather than binding database entities.
- **Access and delete behavior:** entry and note queries are limited to worlds the current user belongs to; role checks are enforced in services. Deleting an entry cascades to its notes; entry types cannot be deleted while entries use them (restrict), and there is no entry-type management screen yet.
- **Validation:**
  - Data annotations with shared length limits from the `EntityValidation` constants class
  - A custom `MustContainLetter` attribute with server-side and client-side validation
  - Service-layer checks for selected entry types, per-world/type entry-name uniqueness, and a maximum of 20 notes per entry
  - A unique database index on `(WorldId, EntryTypeId, Name)`

## Getting started

### Prerequisites

- [.NET SDK 11.0.100](https://dotnet.microsoft.com/download) as pinned by `global.json` (the application itself targets .NET 10)
- SQL Server LocalDB (installed with the Visual Studio ".NET desktop" or "ASP.NET and web development" workloads), or any other SQL Server instance
- The EF Core command-line tool:

  ```
  dotnet tool install --global dotnet-ef
  ```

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

3. Create the database by applying the migrations:

   ```
   dotnet ef database update --project Scriptorium_Nova.Web
   ```

4. Start the application:

   ```
   dotnet run --project Scriptorium_Nova.Web
   ```

5. Open the address printed in the console. With the default launch profile it is `http://localhost:5137` (or `https://localhost:7041` when you use the `https` profile).

The application also applies pending migrations and fills the database with sample data on startup, so step 3 is a safe way to create the database in advance rather than a requirement.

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

The password must satisfy the configured Identity rules: at least 8 characters, including a digit and both lowercase and uppercase characters. The seeded account receives both roles and is marked as email-confirmed. Restart the application after adding or changing these values. Administrator credentials should be kept in user-secrets or a deployment secret store, never in `appsettings.json` or source control.

## Seed data

- **Entry types** (added by the migration): Faction, Location, Character, Artifact and Event.
- **Entries and notes:** on the first run, when the Entries table is empty, a seeder adds a set of sample entries spread across all five types, and a few of them also get notes, so the details page is never empty on a fresh database. Once the table contains data, the seeder does nothing, so restarting the application never creates duplicates.
- **Identity roles and optional administrator:** on every startup, `IdentitySeeder` ensures both roles exist and creates or updates the configured administrator membership.

## Testing

Run the complete test suite from the repository root:

```powershell
dotnet test
```

Tests use the `ScriptoriumNova.Tests` project and an in-memory SQLite database for EF Core scenarios. The current suite has 66 tests covering home controller behavior, audit timestamps, database and Identity seeding, domain exception filtering, and entry, entry-type, note, world and world-access services, including cross-world isolation and role checks. Coverage has not yet been measured.



## Possible future features

- Explicit active-world selection and world-member invitation/management screens
- Parent and child relations between entries
- Paging on the entries list
- Images and rich text for entries
- Many-to-many tags
