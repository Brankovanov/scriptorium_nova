# Implementation Guide: Scriptorium Nova (Further Development)

Working guide for the phases after the Advanced submission. It is a map, not code to paste: what to build, why, pitfalls, how to verify, and suggested commit slices. Read it together with `AGENTS.md` and `CONVENTIONS.md`.

Size guide: S is a weekend, M is one to two weeks of evenings, L is two to four weeks.

## How to work through a phase

1. Create or switch to the local branch (for example `next`). No pushes to the graded repository or branch until evaluation is finalized.
2. For each slice: model, migration, service, tests, controller, views, docs. One commit per slice.
3. Write service tests in the same phase as the service. Extend the role matrix tests with every new action.
4. A phase is **done** only when: its acceptance line is true, `dotnet build` has zero warnings, `dotnet test` passes on a clean clone, coverage is at or above baseline, every new page is reachable from navigation, the README is updated, and the commit history shows slices with clear messages.
5. Nothing from a later phase starts early. Phase 9 CI is the exception (cheap, start early).

## Phase map

| Phase | Focus | Size | Depends on |
| --- | --- | --- | --- |
| 0 | Housekeeping and stabilization | S | none |
| 1 | Connections: status, relationships, tags | L | 0 |
| 2 | Better discovery and world context | M | 1 |
| 3 | Safe rich content: Markdown and cross-links | M | 1 |
| 4 | Public site and read-only API | L | 1, 3 |
| 5 | Trust: revisions, activity log, ownership transfer, comments | L | 0 |
| 6 | Live collaboration: notifications and SignalR | M | 5 |
| 7 | Media: images | M | 4 |
| 8 | Structure: custom attributes, timeline, graphs | L | 1 |
| 9 | Delivery: CI, Azure, logging, rate limiting | M | any time |

Recommended order: 0, 1, 2, 3, 4, then 5, 6, 7, 8. Run Phase 9 CI early and deploy once Phase 4 exists.
Cut order if short on time: Phase 8 (attributes and graphs), 7 (images), 6 (SignalR), then the consistency report. **Never cut** tests, publishing leak tests or authorization checks.

## Decisions already made

1. **Relationships are typed.** Per-world relationship type with a name, an optional inverse name, and allowed source and target entry types. No free-text labels.
2. **Public visibility is per entry.** Any published entry is public, whatever its status. No Canon-only rule.
3. **Public front end is a Razor area** in the same app, sharing services with the read-only API.
4. **Each account has one personal world**, and **entry types are scoped to a world**; entries can reference only a type in their own world.
5. **Relationship type allowed-type sets are scoped to their world.** An empty source or target set means any entry type in that world; non-empty sets explicitly restrict that side.
6. **Choose soft delete for entries and worlds.** Entries and worlds are retained indefinitely in trash until restored; there is no automatic or manual purge interface. Current Authors and Owners can restore entries; only the canonical Owner can restore worlds. A user's last active owned world cannot be trashed by the owner or an administrator. Entry names and world slugs remain reserved. Notes, comments, revisions, tags, relationships, memberships and invitations are retained but hidden. Entry deletion unpublishes the entry; restoration does not republish it. World deletion makes the world Private and revokes its share token; restoration remains Private but preserves entry publication flags, so republishing can expose those entries again. Entry and relationship types cannot be deleted while retained content uses them.

---

## Phase 0: Housekeeping and stabilization (S)

**Goal:** a clean baseline to protect.

- Wait for evaluation feedback; fix whatever graders flag, on the new branch.
- Tag Playwright and LocalDB tests (xUnit `Trait` or a category) so they are opt-in; document the command to run them. `dotnet test` must work on a clean clone with no browser or LocalDB.
- Measure service coverage (`dotnet test --collect:"XPlat Code Coverage"` plus a report generator) and record the number in the README as the baseline.
- Add a "Known limitations" section to the README, phrased as roadmap items.
- Confirm the per-world entry type model and the personal-world rule are documented as design decisions.

**Verify:** fresh clone, `dotnet test` passes with no setup; coverage number is in the README.
**Commits:** tag opt-in tests; document how to run them; record coverage baseline; add limitations section.
**Acceptance:** a clean clone passes `dotnet test` with no browser setup; baseline coverage is recorded.

## Phase 1: Connections: status, relationships, tags (L)

**Goal:** entries connect to each other and can be classified. This is the biggest content gap.

### 1a. Entry status
- `EntryStatus` enum (Draft, Canon, Retconned), default Draft, on `Entry`. Badge in lists and details; editable by authors.
- Migration: existing rows default to Draft.

### 1b. Typed relationships
- Entities: `RelationshipType` (WorldId, Name, optional InverseName, allowed source and target entry types) and `Relationship` (SourceEntryId, TargetEntryId, RelationshipTypeId, CreatedOn).
- Allowed entry types: model as join rows (for example `RelationshipTypeSourceEntryType` and `...TargetEntryType`) or nullable "any" semantics. Decide once and document; empty set meaning "any type" is the simplest.
- Seed default relationship types per world (for example "based in" with inverse "base of", "member of" with inverse "has member"); the owner manages them like entry types. New worlds get the defaults at creation.
- **Pitfall:** two foreign keys to `Entry`: both `Restrict`; the entry service deletes the entry's relationships explicitly before deleting the entry. Relationship type deletion is blocked while relationships use it.
- Service rules (`IRelationshipService`):
  - no self-links;
  - both entries must exist **in the same world** (never trust posted ids);
  - the relationship type must belong to the same world and allow the source and target entry types;
  - no duplicates (unique source, target, type, as an index and a service check);
  - authors and owners add or remove; readers cannot.
- UI: a **Connections** panel on entry details: outgoing and incoming links grouped by type, with the inverse name on incoming links. Add and remove forms for authors; the target picker is a dropdown of entries in the same world, filtered to allowed types. Owner pages for managing relationship types.

### 1c. Tags
- `Tag` (WorldId, Name, unique case-insensitive per world) and explicit `EntryTag` join.
- Comma-separated tag input on the entry form. The service trims, lowercases, de-duplicates and caps at 10 per entry (constant in `EntityValidation`).
- Tags display on entry cards and details. Authors can change them through the entry form; readers can view them. Tags are reused within a world and never shared across worlds. Custom validation attribute for tag format if useful.

**Migration status (17 Dec 2026):** Migration `20261217111846_AddTags` and the model snapshot are generated. The solution builds, the default suite passes (404 tests; 2 SQL Server tests skipped), and both opt-in SQL Server LocalDB migration tests pass against disposable databases. These checks do not apply the migration to the application's configured database.

Before applying to an application database, review the migration and confirm the configured connection string targets the intended development database. Verify that `20261216135307_AddRelationships` is already applied, then run `dotnet ef database update --project Scriptorium_Nova.Web --startup-project Scriptorium_Nova.Web`. Confirm `20261217111846_AddTags` appears in that database's `dbo.__EFMigrationsHistory`. Back up existing data before upgrading. Phase 1 remains incomplete until the acceptance scenario below is manually verified and Phase 0 requirements are met.

### Tests
Relationship rules (self, cross-world, duplicate, type constraints, explicit delete by service), type deletion blocked, tag normalization, cap, role checks on every new action, tampered posted ids.

**Suggested commits:** add entry status; add relationship type entity and configuration; add relationship entity and migration; add relationship type seeding; add relationship service with tests; add connections panel; add relationship type management; add tag entities; add tag service with tests; add tag input to entry form.
**Acceptance:** you can link a faction to its capital with the type "based in", tag entries, and a reader cannot change any of it.

## Phase 2: Better discovery and world context (M)

**Goal:** finding things scales, and the user always knows which world they are in.

- Extend `EntryQuery`: search on name and summary (escape LIKE wildcards), filter by tag, status, creator, recently modified; stable sorting with a tiebreaker.
- Tag list page with usage counts; clicking a tag filters entries.
- Optional active-world selector in the navbar (remember the choice), keeping the all-worlds view available.
- World dashboard: counts per type, recent edits (`ModifiedOn`), tag cloud.
- `_Pager` and the filter bar preserve the active filters in the query string.

**Tests:** filter combinations; paging boundaries (first page, last page, empty result, page past the end); wildcard characters in search input; active world never lets a user see a world they are not a member of.
**Suggested commits:** extend entry query model; add tag and status filters; add tag list page; add active-world selector; add world dashboard; tests per slice.
**Acceptance:** filters and paging stay intact across pages, and the active world persists while browsing.

## Phase 3: Safe rich content (M)

**Goal:** Markdown that cannot hurt anyone, and cross-links that cannot leak.

**Progress:** Entry details and the author-only preview use Markdig with raw HTML disabled, HtmlSanitizer with a small Markdown-only allow-list, and case-insensitive cross-links resolved only within the authorized world. Stored entry details remain raw Markdown; notes and comments remain plain text. Unknown or ambiguous cross-links render as missing-page links.

- `IContentRenderer`: Markdig with raw HTML disabled, then a sanitizer (for example HtmlSanitizer) as a second layer. Store raw Markdown, render at read time. Only the sanitized result goes through `Html.Raw`.
- Cross-links: replace `[[Entry Name]]` with a Markdown link whose URL is built only from the resolved entry id and an escaped label; case-insensitive, same world only; unresolved names render as a visibly different "missing page" link. Never splice user text into HTML or URLs.
- Preview while editing (a POST endpoint that returns rendered HTML for the same world); plain text stays a valid fallback.
- Decide once whether notes and comments render Markdown or stay plain; document it.

**Tests:** `<script>` tags, `<img onerror>`, event handlers, `javascript:` URLs, raw tags shown as visible text, cross-links to other worlds not resolved, unknown names, labels containing `]` or Markdown syntax.
**Suggested commits:** add content renderer with sanitizer; add renderer tests; add cross-link resolution; add preview endpoint; apply renderer to entry details.
**Acceptance:** hostile input is inert in every field, and cross-links never leak another world's entries.

## Phase 4: Public site and read-only API (L)

**Goal:** the main goal: publish a world publicly (like newportmaeve.com) while keeping the permission model intact. Three surfaces over one service layer: the private UI, a server-rendered public area, a JSON API.

**Progress:** The model, owner controls, `IPublishingService`, public gallery/world/entry pages, filtered DTO API, OpenAPI document, per-world CORS, no-store/noindex headers and unpublished-content filters are implemented. Migration `20261218092128_AddPublicPublishing` backfills unique slugs and has been tested on empty and populated disposable SQL Server databases. A Chromium journey verifies publishing, anonymous access, unpublishing, unlisted access and a cross-origin API request on a disposable database. The migration is applied to the verified LocalDB application database; the app applies pending migrations on startup. Phase 4 acceptance still requires manual verification on the intended environment and the other phase gates.

- Model: `World.Visibility` (Private, Unlisted, Public), unique `Slug`, random share token for unlisted links, `Entry.IsPublished`. Owner-only controls.
- **`IPublishingService` is the one gate** (central risk). Rules: any published entry is exposed whatever its status; cross-links, relationships and tags pointing at unpublished entries are removed from public output; unlisted worlds are reachable only with the token and carry `noindex`; private worlds return 404 to anonymous users.
- Public area (`Areas/Public`): gallery of public worlds, world home, entry pages, browse by type and tag, search; read-only layout; no authoring chrome, no comments.
- API: `api/v1/public/worlds/{slug}/...` for world, entries (paged), entry, tags, relationships. DTOs only, cache headers or ETag, OpenAPI docs, per-world allowed origins for CORS (an owner setting).
- Public rendering reuses `IContentRenderer` but resolves cross-links only to published entries.
- Later options (not in this phase): API keys, publish webhooks, custom domains.

**Tests (mandatory):** nothing unpublished ever appears in public output, including through entry pages, links, relationships, tags, search, paging and API responses; wrong slug or token gives 404; unlisted not listed in the gallery; CORS only for allowed origins.
**Suggested commits:** add visibility and slug to world; add IsPublished to entry; add publishing service with leak tests; add public area layout; add public entry pages; add public search; add API controllers and DTOs; add CORS and cache headers; add OpenAPI.
**Acceptance:** a world can be published, viewed anonymously, and consumed from another origin, with unpublished content provably absent.

## Phase 5: Trust: revisions, activity log, ownership transfer, comments (L)

**Goal:** mistakes are recoverable and sensitive actions are traceable.

**Progress:** Entry and world trash and restore are implemented; see the retention and publication policy in decisions. Revision migration `20261218095701_AddEntryRevisions` gives existing entries an unattributed baseline at migration time. Entry creation and editing atomically record snapshots with the author and optional change note. Authors can review revision history, compare any snapshot with the current entry, and restore a snapshot as a new revision. History and restore require author access to the entry's current world and every revision's recorded world; restore applies the content to the entry's current world and type. The original author and edit time of a migration baseline cannot be inferred. Entry edits and restores use a concurrency token; stale edits are rejected with a reload-and-reapply message. The publishing, revision, concurrency, comment, activity-log, entry-trash and world-trash migrations have been applied to the configured LocalDB database after backup. The app applies pending migrations at startup. Phase 4 environment acceptance and the phase gates remain pending; do not claim Phase 5 acceptance until those checks are completed.

- **Soft delete:** entry and world trash and restoration implemented with indefinite retention and no purge interface. Migrations `20261218121356_AddEntryTrash` and `20261218122745_AddWorldTrash` have been applied to the configured LocalDB database.
- **Revisions:** `EntryRevision` snapshot (name, summary, details, status), author, time, change note, written on every save **in the same transaction**. History page, diff, restore as a new revision. Implemented an `Entry.RowVersion` concurrency token with a clear conflict message.
- **Activity log:** invitation and membership changes, ownership transfer, entry/world deletion and restoration, direct deletion of notes, comments, relationships and their types, publishing changes, revision restoration, self-service password and confirmed email changes, administrator password recovery, and administrator lock, unlock and role changes are recorded transactionally. Recovery uses a system actor because the offline command does not authenticate an application user. Account-change records contain neither credentials nor email addresses. Owners see their world's last 200 records; administrators see the global last 200, including trashed worlds. Earlier activity is not backfilled; coverage of other sensitive actions is incomplete. Migration `20261218115830_AddActivityLog` has been applied to the configured LocalDB database.
- **Ownership transfer:** confirmed transfer to an existing member; the former owner remains an author and must own another world. The transfer is transactional and checks the single-owner invariant, and is logged.
- **Comments:** `Comment` entity; readers can comment; comment authors delete their own; owners delete any. `_CommentItem` partial. Comments are plain text and visible only to members of the entry's world. Migration `20261218113119_AddComments` has been applied to the configured LocalDB database. Entry and world trash retain comments.

**Validation:** On 18 December 2026, 546 tests passed with one opt-in SQL Server test skipped; both opt-in SQL Server tests passed separately. Service line coverage was 95.8%, above the 91.8% baseline, and the isolated build had zero warnings. A clean clone of commit `611226f` also passed 546 tests after dependency restore. Browser journeys passed on disposable databases, but manual acceptance in the intended environment remains outstanding.

**Tests:** role matrix extended; transfer invariants (exactly one owner before and after); revision written in the same transaction; restore creates a new revision; conflict handling (simulate `DbUpdateConcurrencyException` on SQLite); log entries written for each sensitive action.
**Acceptance:** an accidentally overwritten entry can be restored, and every sensitive action leaves a log entry.

## Phase 6: Live collaboration (M)

**Progress:** In-app invitation and comment notifications are stored with their triggering actions and shown only to their recipients; comment notifications disappear when access is lost. No historical events are backfilled or emailed. Entry viewers receive content-free SignalR invalidations and fetch an authorized, uncached fragment for comments and edits without navigating; unsent form values are retained. Each instance checks its own connections against the shared database in serializable transactions before delivery, so logout, lockout, membership removal and entry or world access changes stop subsequent updates across instances. Polling is approximately once per second, adds database load per viewer, and may be delayed under load; failures are logged and the affected connection is closed. Multi-instance deployments require a shared SQL Server database and shared Data Protection keys and application name. Legacy cookies must sign in again, and expired session rows are not automatically purged. Migrations `20261218130755_AddNotifications` and `20261218141940_AddUserSessions` have been applied to the configured LocalDB database after verified backups; back up other targets before applying migrations or restarting, because startup applies them automatically. Chromium acceptance tests cover two browsers and two application instances; Phase 4 and 5 acceptance gates remain pending.

- In-app notifications for invitations (received, accepted, declined) and comments; email stays optional behind the existing SMTP setting.
- SignalR hub pushing new comments and edits to people viewing the same entry: one group per world, **join authorized by membership**. Non-members get nothing, not an error that reveals the world. Remove a member from the group when they are removed from the world.

**Validation:** On 18 December 2026, 581 unit and integration tests passed with two opt-in SQL Server test cases skipped; all four SQL Server migration and revocation tests passed separately. The isolated solution build had zero warnings, and Chromium tests passed for public publishing and two-browser collaboration across one and two application instances. The session migration was applied to LocalDB after a checksum-verified backup, with existing row counts unchanged. Phase 6 clean-clone and coverage gates have not yet been verified.

**Tests:** join authorization; group membership removed on member removal.
**Acceptance:** a second browser sees a new comment without refreshing, and a removed member stops receiving updates.

## Phase 7: Media: images (M)

**Progress:** Entry galleries and cover images are implemented. Migration `20261219114120_AddEntryMedia` is applied to the configured development LocalDB and has been reviewable in EF migrations history. Uploads accept JPEG, PNG and WebP, validate the file signature and decoded image, cap uploads at 10 MB, re-encode files to remove source metadata, generate random stored names and create 320x240 thumbnails. Files are stored under `App_Data/EntryMedia` outside the web root. Private file endpoints enforce world membership and Author upload/delete permissions. Public entry DTOs and pages include only media belonging to published entries, and public file endpoints re-check world visibility and unlisted tokens.

Migration `20261219114120_AddEntryMedia` creates the media table and cover index. It has been generated and the solution builds with zero warnings, but it has not been applied to an application database. Back up and review the target connection before applying it, and verify its history row; startup also applies pending migrations.

- Entry gallery plus cover image. Validate content type by **file signature**, enforce a size limit, random stored names, re-encode to strip metadata. Thumbnails on upload.
- Store outside the web root and serve through a controller that checks world access (or use blob storage). Published entries expose only published images.

**Tests:** wrong signature, oversize file, cross-world access, public leak check.

## Phase 8: Structure: attributes, timeline, graphs (L)

**Progress:** Custom attribute definitions and values, entry forms, public DTO output, timeline fields, graph JSON, a timeline page and a consistency report are implemented. The migration `20261219134411_AddCustomAttributesAndTimeline` is applied to configured development LocalDB. Phase 7 and earlier acceptance gates remain pending.

- **Custom attributes:** `AttributeDefinition` per entry type (types are already per world): name, data type (text, number, date, choice, entry reference), required flag, order; `AttributeValue(EntryId, DefinitionId, Value)` validated by data type. Entry-reference values must resolve within the same world.
- **Timeline:** optional in-world date on events as sortable integers (era, year, month, day) so custom calendars stay possible.
- **Graphs:** JSON endpoint of nodes and edges for a world or an entry's neighborhood; render with Cytoscape or vis-network.
- **Consistency report:** duplicate names, orphan entries, broken `[[links]]`, old drafts.

## Phase 9: Delivery and operations (M, any time)

**Progress:** A Windows GitHub Actions workflow restores, builds and runs the default unit/integration suite and uploads coverage artifacts. The app exposes `/health`, public pages and API endpoints use a per-IP fixed-window limiter, and startup logs use ASP.NET Core structured logging. Deployment guidance records SQL Server, Azure App Service, Data Protection keys and explicit migration steps.

- GitHub Actions: build and test on every push; publish the coverage number.
- Azure deployment (App Service, Azure SQL, blob storage if Phase 7 is done); secrets in app settings or Key Vault; migrations as an explicit deploy step, not on startup in production.
- Structured logging, health checks, rate limiting on public and API endpoints, HTTPS and HSTS.
- Expand the README: architecture decisions, authorization model, API reference.

---

## Risks

| Risk | Mitigation |
| --- | --- |
| Public output leaking unpublished or other-world content | One publishing service, DTOs only, dedicated leak tests, review every link and relationship path |
| Cascade path errors on relationships | Both foreign keys `Restrict`; delete relationships in the service |
| XSS through Markdown and cross-links | Raw HTML disabled plus sanitizer; URLs built only from resolved ids |
| Authorization drift as features grow | One access service; extend the role matrix tests with every new action |
| Scope creep | One phase at a time; the acceptance line must be true before moving on |
| Pushing to the graded branch too early | Phase 0 rule: local branch until evaluation is finalized |

## Phase gate checklist

Before starting the next phase: zero build warnings; all tests pass from a clean clone; coverage at or above baseline; app runs from a clean database; every page is reachable from navigation; README updated; commits are slices with clear messages; decisions made in this phase are recorded in "Decisions already made".
