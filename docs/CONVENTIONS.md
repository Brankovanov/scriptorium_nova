# Conventions: Scriptorium Nova

How code in this repository is written and reviewed. Agents use this as the review checklist; Georgi uses it as the standard for his own code. Rules marked **MUST** are never relaxed.

## 1. Architecture

```
Web project
  Areas/Admin, Areas/Public (Phase 4)   area controllers and views
  Controllers/                          thin; no business logic, no DbContext
  Views/, Views/Shared/                 Razor; partials prefixed with _
  ViewModels/<Feature>/                 form, list item, details, query models
  Services/Interfaces, Implementations  all business rules and authorization
  Data/                                 DbContext, Models, Configurations, Migrations, Seeding
  Common/                               EntityValidation, domain exceptions, base classes, helpers
Tests project(s)                        unit, service (SQLite), controller, view, migration, Playwright (opt-in)
```

- **MUST:** controllers depend on interfaces only. Services return view models or DTOs. Entities never reach views, JSON or the API.
- Services are registered with `AddScoped`. Singletons never capture scoped services or `DbContext`.
- One service per aggregate or concern (`IEntryService`, `IWorldAccessService`, `IRelationshipService`, `IPublishingService`, ...). Split a service when it gets two unrelated reasons to change.
- Programming to interfaces matters for tests: anything that touches `HttpContext` (current user, clock, email) sits behind an interface (`ICurrentUserService`, a clock abstraction, `IEmailSender`).

OOP the graders look for, and where it lives: encapsulation (entity invariants and service rules), inheritance (`AuditableEntity` for `CreatedOn` and `ModifiedOn`; a base `AdminController`), abstraction (service interfaces), polymorphism (interface implementations, for example email senders or content renderers). Do not force `AuditableEntity` onto join entities.

## 2. Authorization and world scoping

- **MUST:** every service method touching world data receives the current user context and `worldId`, then calls `IWorldAccessService` (get role, require minimum role) before doing anything else.
- **MUST:** entity lookups filter by `Id` **and** `WorldId`. A lookup by `Id` alone is a bug.
- **MUST:** non-members get `NotFoundException` (mapped to the 404 page). Members with too low a role get `ForbiddenException` (mapped to the access-denied page).
- Policies (`WorldReader`, `WorldAuthor`, `WorldOwner`) may gate controllers by role, but services re-check as defense in depth.
- View models carry permission flags (`CanEdit`, `CanComment`, `CanManageMembers`) to hide buttons. The server still enforces.
- Role matrix:

| Action | Reader | Author | Owner |
| --- | --- | --- | --- |
| View world, entries, notes, relationships | yes | yes | yes |
| Comment | yes | yes | yes |
| Create, edit, delete entries, notes, tags, relationships | no | yes | yes |
| Delete others' comments | no | no | yes |
| Edit or delete world, manage members, entry types, relationship types | no | no | yes |

- Global Identity roles: `User`, `Administrator`. The Admin area uses `[Authorize(Roles = "Administrator")]` and locks users instead of deleting them.
- Exactly one owner per world; the owner cannot be removed or demoted except through ownership transfer (Phase 5).

## 3. Typed failures and error handling

- Expected failures: `NotFoundException`, `ForbiddenException`, and `ModelState` errors for validation. Nothing returns `null` to signal "not allowed".
- One central place maps exceptions to pages (exception filter or middleware). Controllers do not try/catch these.
- Pages: custom 400, 403, 404 through `UseStatusCodePagesWithReExecute` and one generic status view; custom 500 through `UseExceptionHandler`.
- No empty catch blocks. No stack traces shown to users. Log the exception, show a friendly message.
- Concurrency: `RowVersion` token on `Entry` (Phase 5) and a clear conflict message through `DbUpdateConcurrencyException` handling.

## 4. Controllers and views

- Action shape for forms: GET builds the view model (including dropdown lists); POST checks `ModelState.IsValid`, calls the service, catches nothing expected, and **redirects after success** (PRG). On failure, return the same view with dropdowns **refilled**.
- `AutoValidateAntiforgeryTokenAttribute` registered globally; every state change is POST; `[ValidateAntiForgeryToken]` is not needed on each action but delete and state changes are never GET.
- Attribute routes under `worlds/{worldId:int}/...`. Return `NotFound()` or let the service throw for unknown ids.
- Views: `asp-validation-for` and a validation summary on every form; `_ValidationScriptsPartial` through `@section Scripts`; Bootstrap utilities first, custom CSS in `site.css`.
- Partials for repeated UI (`_EntryCard`, `_Pager`, `_NoteItem`, `_CommentItem`, filter bar). Partials receive view models, not entities.
- Every page is reachable from navigation. Empty states, delete confirmation pages, active-link highlighting.
- Razor encodes output by default. `Html.Raw` is allowed only on the output of `IContentRenderer` (sanitized).

*Angular analogy:* a view model is the typed form model; the service is the facade your component would call; PRG replaces "navigate after save".

## 5. Validation

Four layers, all required:

1. **Annotations** on view models (`[Required]`, `[StringLength]` with min and max, friendly `ErrorMessage`), enforced client side (unobtrusive validation) and server side.
2. **Custom validation attribute** (for example, a name must contain at least one letter; another for tag format).
3. **Service rules** reported through `ModelState.AddModelError` (uniqueness per scope, existence of referenced ids within the same world, caps such as 20 notes or 10 tags per entry, invariants).
4. **Database constraints:** `HasMaxLength`, required columns, unique indexes, check constraints where sensible.

- **MUST:** all length limits and caps come from `EntityValidation`; no magic numbers in annotations, configuration or services.
- Always retest forms with JavaScript disabled.

## 6. EF Core

- Configuration lives in `IEntityTypeConfiguration<T>` classes under `Data/Configurations`.
- **MUST:** every user foreign key (`World.OwnerId`, `Entry.CreatedById`, `Note.AuthorId`, `Comment.AuthorId`, `WorldMember.UserId`) is `Restrict`.
- **MUST:** `Relationship` has two foreign keys to `Entry`, both `Restrict`. `IEntryService` deletes the entry's relationships explicitly before deleting the entry.
- Cascades: world to members, entries, tags, entry types, relationship types; entry to notes, comments, entry tags. Entry type deletion is blocked while entries use it; relationship type deletion is blocked while relationships use it.
- Reads: `AsNoTracking`, project to view models with `Select`, no entities in views, no lazy loading.
- Queries: `EntryQuery` and `PagedResult<T>`; filters, stable ordering (add a tiebreaker such as `Id`), then `Skip` and `Take`.
- Search: `EF.Functions.Like` with an escape character; escape `%`, `_` and the escape character in user input.
- Time: UTC `DateTime` for sortable columns (SQLite cannot order `DateTimeOffset`). `AuditableEntity` sets `ModifiedOn`.
- Migrations: one migration per model slice, named for what it does, reviewed before commit. Never edit an applied migration; add a new one. Production applies migrations as an explicit deploy step, not on startup.
- Seeding: idempotent, runs only when tables are empty or the specific rows are missing; admin and demo credentials come from configuration or user-secrets, never hardcoded in committed files. Demo users are development-only.

## 7. Content and security

- Markdown: store raw Markdown, render at read time with `IContentRenderer` (Markdig with raw HTML disabled, then a sanitizer as a second layer). Only the sanitized result passes through `Html.Raw`.
- Cross-links: `[[Entry Name]]` is replaced by a Markdown link whose URL is built only from the resolved entry id and whose label is escaped; matching is case-insensitive and restricted to the same world; unresolved names render as a distinct "missing page" link. User text is never spliced into HTML or URLs.
- Decision to document once: notes and comments are either plain text (auto-escaped) or rendered Markdown. Current state: plain text.
- Checklist: antiforgery global; view-model binding only; no raw SQL; HTTPS redirection and HSTS outside development; lockout and password policy; secrets in user-secrets or environment variables; try `<script>`, `<img onerror>` and `javascript:` payloads in every text field.
- Public surface (Phase 4): see the guide. Single `IPublishingService`, DTOs only, leak tests mandatory.

## 8. Naming and style

- C#: PascalCase types and members, `_camelCase` private fields, `I` prefix for interfaces, `Async` suffix on async methods, no abbreviations except well-known ones.
- Services: `EntryService : IEntryService`. View models: `EntryFormViewModel`, `EntryListItemViewModel`, `EntryDetailsViewModel`. Controllers: plural resource names. Partials: leading underscore.
- Nullable reference types on; zero warnings; no unused usings; no commented-out code; no `TODO` without a roadmap item.
- Messages and terminology consistent across the UI (Entry, Entry type, World, Member, Invitation).
- Public API (Phase 4): `api/v1/public/worlds/{slug}/...`, DTOs named `*Dto`, JSON camelCase, OpenAPI documented.

## 9. Tests

- xUnit; Moq or NSubstitute; SQLite in-memory with a shared open connection through a small `TestDbFactory` (it enforces unique indexes and foreign keys, unlike the EF in-memory provider); `ICurrentUserService` mocked.
- **Same phase as the service.** A service without tests does not count as done.
- Every new action gets a role test (reader, author, owner, non-member, other world's member). Include tampering cases: posted ids from another world.
- Controller tests: unknown id gives `NotFound`, successful POST redirects, invalid model returns the form with dropdown refilled.
- Helper and attribute tests: custom validation attributes, slug helpers, renderer.
- Concurrency tests on SQLite: simulate `DbUpdateConcurrencyException` or use a manual Guid token.
- Playwright and LocalDB tests are opt-in (tagged); default `dotnet test` runs anywhere.
- Coverage: service layer stays at or above the recorded baseline; never below 65%.

## 10. Git and documentation

- One slice per commit: model, migration, service, tests, controller, views, docs. Never bulk-commit and never squash a phase.
- Message format: imperative, specific, one line, optionally with a body. Good: `Add relationship service with same-world checks`. Bad: `fixes`, `update`, `WIP`.
- Work on a local branch (for example `next`). No pushes to the graded repository or branch until evaluation is finalized.
- README is updated in the same phase as the feature: features, design decisions, architecture, validation, security measures, seeding and demo accounts, setup, test commands and coverage number, known limitations, ER diagram (Mermaid).
- No secrets or machine-specific paths in the repository or its history.
