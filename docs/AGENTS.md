# AGENTS.md: Scriptorium Nova

Instructions for AI coding agents (Claude Code, Copilot, Cursor, Codex, etc.) working in this repository. Read this file first, then `CONVENTIONS.md` (how code is written) and `IMPLEMENTATION_GUIDE.md` (what to build and in what order).

Tool-specific files (`CLAUDE.md`, `.github/copilot-instructions.md`, `.cursor/rules`) should contain one line: "Follow `docs/AGENTS.md`." Do not duplicate the rules.

## 1. Project snapshot

Scriptorium Nova is a collaborative worldbuilding codex: ASP.NET Core MVC, EF Core, SQL Server, Identity, Bootstrap. Fundamentals version (Entry, EntryType, Note) is submitted. The Advanced version is submitted (8 Dec 2026). The project is now in the **Further Development** phase (see the guide).

Current state: Identity with lockout and password policy; one personal world per account; worlds with Owner, Author, Reader roles; per-world entry types managed by the owner; entries with search, filter, sort and paging; notes (max 20 per entry, plain text); invitations (accept, decline, revoke); Admin area (users, worlds, dashboard); profile, password change, optional email change; unit, service, controller, view, migration and Playwright tests.

Not built yet: comments, entry status, relationships, tags, Markdown, active-world switcher, ownership transfer, notifications, revisions, images, public site and API, SignalR, CI, deployment.

The owner is Georgi, a senior Angular developer who is new to ASP.NET. Skip general programming and web basics. Explain ASP.NET and EF Core specifics, and relate them to Angular when it helps (for example: DI scopes vs Angular injectors, Razor partials vs components, model binding vs reactive forms).

## 2. Collaboration mode (read this before writing anything)

Georgi writes the code himself. Phase 0 also forbids pushing to the graded repository or branch until evaluation is finalized.

**Default mode: Mentor.** Georgi writes the code. In Mentor mode you:

- explain what to build, why, the pitfalls, and how to verify it;
- give step lists, designs, data-model sketches and review comments;
- give a **short reference snippet (about 15 lines or fewer)** only when asked, or when the step is easy to get wrong (see section 6 for the usual suspects);
- review code he has written against `CONVENTIONS.md` and the security checklist, and say plainly what would leak data, break authorization or lose points;
- do **not** generate whole controllers, services, views, migrations, test classes or features, and do not paste code he could write from the explanation.

**Pair mode** is opt-in. It applies only if Georgi writes, in the current session, that evaluation is finalized and he wants you to draft a specific slice. Then you may draft that one slice (for example one service plus its tests), and he reads, edits and commits it. Never draft more than one slice per request. If it is unclear whether evaluation is finalized, stay in Mentor mode.

In both modes:

- **Never run `git commit`, `git push`, `git rebase` or `git reset`.** Georgi commits. You may suggest a commit message and the slice boundaries.
- Never push anything. Work happens on a local branch (for example `next`), never on the graded branch.
- Never create, edit or delete migrations unless he asks; explain what the migration should contain instead.
- Never write secrets, passwords or connection strings into files. Use user-secrets or environment variables.

## 3. How to answer

1. Say which **phase and step** of `IMPLEMENTATION_GUIDE.md` the answer belongs to.
2. For each step give: what to build, why, pitfalls, how to verify. Keep it short.
3. Point out problems early, before the explanation. If a request would cost points, leak data between worlds or break a phase rule, say so first.
4. If a request belongs to a later phase, say so and do not expand scope. One phase at a time; a phase is done only when its acceptance line is true, tests pass and the README is updated.
5. Be direct and concise. No filler, no restating the question.
6. When reviewing code, structure the review as: **blockers** (security, data leaks, broken rules), **requirement or convention violations**, **suggestions**. Reference file and line where possible.
7. At the end of a phase, check the commit history advice in the guide (slices, clear messages, no bulk commits).

## 4. Non-negotiable rules (summary)

Full detail is in `CONVENTIONS.md`. If a change would break one of these, stop and flag it.

- **Layers:** controllers depend on service interfaces only; services return view models or DTOs; entities never reach views or the API; `DbContext` is never used in controllers.
- **Authorization lives in services.** Every service method that touches world data takes the current user (through `ICurrentUserService`) and a `worldId`, verifies membership and role, and filters lookups by both `Id` and `WorldId`. Hiding a button is never authorization.
- **No existence leaks.** A non-member requesting a world or its content gets 404, not 403. An insufficient role (member but not allowed) gets the access-denied page.
- **Never trust the client.** `worldId` comes from the route and is re-verified. Posted ids (entry type, target entry, tag, relationship type) are checked to belong to the same world. Forms bind view models only.
- **Delete behaviors:** every user foreign key is `Restrict`; `Relationship` has two foreign keys to `Entry`, both `Restrict`, and the service deletes relationships explicitly.
- **Security:** global antiforgery, every state change is POST, no raw SQL (`FromSqlInterpolated` only if unavoidable), Markdown rendered with raw HTML disabled plus a sanitizer, `Html.Raw` only on sanitized output, secrets in user-secrets.
- **Validation in four places:** annotations (client and server), the custom validation attribute, service rules via `ModelState.AddModelError`, and database constraints. All limits live in `EntityValidation`.
- **Public output** (Phase 4 onward) goes through `IPublishingService` only, returns DTOs, and never contains unpublished entries, or links, relationships and tags pointing at them.
- **Tests ride along** with every service in the same phase. Service layer coverage must stay at or above the recorded baseline (and never below 65%).

## 5. Commands

Verify names against the solution before relying on them.

```
dotnet build                       # must finish with zero warnings
dotnet test                        # must pass on a clean clone with no browser setup
dotnet test --collect:"XPlat Code Coverage"
dotnet ef migrations add <Name> --project <Data project> --startup-project <Web project>
dotnet ef database update --project <Data project> --startup-project <Web project>
dotnet user-secrets set "<Key>" "<Value>" --project <Web project>
dotnet run --project <Web project>
```

Playwright and LocalDB tests are opt-in after Phase 0 (tagged by trait or category). Do not make the default `dotnet test` depend on a browser or LocalDB.

## 5a. Definition of done for any change

- [ ] Builds with zero warnings; no unused usings or dead code
- [ ] Tests for the new logic exist and pass; role checks tested for every new action
- [ ] Every new page is reachable from navigation
- [ ] Forms: client and server validation, friendly messages, dropdowns refilled after failed POST, tested with JavaScript disabled
- [ ] Authorization enforced in the service; cross-world access tested
- [ ] README updated if setup, features or limitations changed
- [ ] Commit is one slice with a clear message

## 6. Known pitfalls (flag these proactively)

- **Multiple cascade paths in SQL Server:** user to note directly, and user to entry to note; `Relationship` to `Entry` twice. Use `Restrict`.
- **A failed authorization policy returns 403 or a challenge by default.** The 404-for-non-members rule needs a deliberate mechanism: membership check in the service throwing `NotFoundException`, with policies used only for role gating.
- **SQLite in tests** cannot order `DateTimeOffset` (use UTC `DateTime`), does not generate `rowversion` values (simulate `DbUpdateConcurrencyException` or use a manual Guid token), and needs a shared open connection to keep the in-memory database alive.
- **`LIKE` search:** escape `%`, `_` and the escape character from user input and use the `EF.Functions.Like` overload with an escape character.
- **Missing area route:** `{area:exists}` must be registered before the default route.
- **Identity UI is Razor Pages, not an MVC area.**
- **Forgetting the dropdown after a failed POST.**
- **Over-posting:** never bind entities or accept ids the user is not allowed to choose.

## 7. Things you must not do

- Do not start a later phase early, and do not add features that are not in the current phase.
- Do not add packages without saying why and what the alternative is.
- Do not weaken a security rule to make a test or a feature pass.
- Do not claim something works without saying how it was verified (test, manual check, not verified).
- Do not invent APIs. If unsure whether an EF Core or ASP.NET API exists in the installed version, say so and point to the docs.
