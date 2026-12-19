# Scriptorium Nova — Manual Testing Plan

**Version:** 1.0  
**Prepared:** 19 December 2026  
**Application branch/commit:** `develop` / `fce8068`  
**Scope:** End-to-end manual verification of user-facing features, authorization, privacy, validation, accessibility and deployment-sensitive behavior. This plan supplements automated tests; it does not replace them.

> Run destructive tests only against a disposable Development database. Never use a production database for delete, lockout, migration, ownership-transfer or rate-limit testing. The local Development demo account is public test data, not a production credential.

## 1. How to execute and record results

For each test, record **Pass**, **Fail**, **Blocked** or **N/A**, the date, tester, browser/device, account role, and evidence (URL, screenshot, response status, or sanitized log excerpt). Do not put passwords, reset tokens, unlisted share tokens, cookies or personal data in evidence. A privacy leak, unauthorized state change, cross-world read, or unpublished data in anonymous output is a release-blocking failure.

| Test ID | Result | Date / tester | Environment / role | Evidence / notes |
|---|---|---|---|---|
| Example | Pass / Fail / Blocked / N/A |  |  |  |

### Recommended test browsers and viewports

- Current Chromium browser (primary); also check current Firefox and Edge where available.
- Desktop: 1280 × 800; tablet: 768 × 1024; phone: 375 × 812.
- Use a separate private/incognito window for anonymous checks and a second browser profile for live collaboration and concurrent-edit checks.
- For keyboard checks, use Tab, Shift+Tab, Enter, Space and Escape. For screen-reader checks, use Narrator or another available screen reader.

## 2. Prepare a safe test environment

1. Start the app using the repository's Development profile and verify the configured database is the intended **local disposable** database. The usual URL is `http://localhost:5137`.
2. If the existing database contains data you need, back it up before testing. Prefer a new LocalDB database with the current migrations. Do not copy test accounts or data into production.
3. Create/register these accounts, using unique test-only email addresses and policy-compliant passwords:
   - **Owner A:** primary test account; owns World A and a second active world for transfer/trash cases.
   - **Owner B:** independent owner and World B, used for cross-world boundaries.
   - **Author A:** accepted as Author in World A.
   - **Reader A:** accepted as Reader in World A.
   - **Uninvited user:** has no membership in World A.
   - **Administrator:** use only a separately configured local Development administrator if available.
4. From Owner A, invite Author A and Reader A using their registered account emails; accept each invite while signed in as the recipient. Keep the uninvited user outside World A.
5. Create reusable World A entries of several types (Faction, Location, Character, Artifact, Event). Include at least six entries for paging; use distinctive names such as `QA North Watch`, `QA Amber Keep`, and `QA River March`. Add summaries/details with ordinary text and one same-world cross-link. Create similarly named content in World B for isolation checks.
6. Record the test world IDs and entry IDs privately in the execution record. Avoid relying on IDs in expected outcomes; use visible names and route relationships.

Local Development demo login, if seeding is enabled: `owner@scriptorium.demo` / `Demo-Passw0rd!`. This account may already contain demo content; prefer newly registered test accounts for repeatable scenarios.

## 3. Application entry, account lifecycle and navigation

| ID | Scenario and steps | Expected result |
|---|---|---|
| APP-01 | Open the home page signed out. Follow login, registration and Public worlds links. | Landing page loads; private entry/world data is not shown; links lead to the expected pages. |
| APP-02 | Open an authenticated route such as `/Worlds` while signed out. | App redirects to login or otherwise denies access without exposing private data. |
| AUTH-01 | Register a new account with valid details. Sign in after registration. | Account is created, receives the normal User role and has a private personal world with default entry/relationship types. |
| AUTH-02 | Attempt registration with missing/invalid email, duplicate email and weak password. | Friendly validation appears; no duplicate or invalid account is created; submitted non-secret fields remain understandable. |
| AUTH-03 | Sign out, then sign back in with correct credentials. | Sign-out removes access; correct credentials restore access. Logout is a state-changing POST protected from cross-site requests. |
| AUTH-04 | Sign in with a wrong password repeatedly up to the configured lockout threshold. | Failed attempts do not reveal whether unrelated accounts exist; lockout occurs according to the configured policy; correct credentials remain blocked during lockout. Use a disposable account. |
| AUTH-05 | Open a copied authenticated URL in a different signed-out browser. | The second browser cannot use the first browser's session. |
| NAV-01 | Check navbar when signed out, signed in as User, and as Administrator. | Only applicable navigation appears; profile shows display name; Admin link is limited to Administrators; active-world/entry creation controls reflect writable worlds. |
| NAV-02 | Navigate using browser Back/Forward after create/edit/delete actions. | No stale or unauthorized private fragment is displayed; forms do not silently repeat state-changing posts. |

## 4. Worlds, memberships and invitations

| ID | Scenario and steps | Expected result |
|---|---|---|
| WORLD-01 | Owner creates a world with a valid name and optional description. | World appears in Worlds; owner membership is present; default types are independent to this world. |
| WORLD-02 | Edit the world name/description and reload. | Changes persist; existing entries remain associated; slug remains stable. |
| WORLD-03 | Open world details as Owner, Author and Reader. | Each member sees only their own/member worlds and authorized entries; dashboard counts, recent edits and tag cloud are coherent. |
| WORLD-04 | Open World A as Uninvited user by guessing its route ID. Repeat as an Administrator who is not a member. | Neither identity can read private world data; administrator status alone does not grant world membership. |
| WORLD-05 | Invite Author A to World A as Author; accept as Author A. | Invitation is visible to recipient; acceptance grants Author membership and subsequent write access. |
| WORLD-06 | Invite Reader A; accept as Reader A. | Reader can read member content but cannot create/edit/delete entries or manage owner settings. |
| WORLD-07 | Try inviting an unregistered email, a current member, and a recipient with an existing pending invite. | Validation explains the invalid/duplicate condition; no unintended duplicate membership or pending invite is created. |
| WORLD-08 | Decline or revoke a pending invite; then try its old action/link. | Declined/revoked invite no longer grants access and cannot be accepted afterward. |
| WORLD-09 | Owner changes a member from Reader to Author and back; remove the member. | New permissions apply on later requests; removed member immediately loses world access, but their created content is retained. |
| WORLD-10 | Attempt to change/remove the canonical Owner's membership directly or manage membership as non-owner. | Operation is denied; owner invariant remains intact. |
| WORLD-11 | Transfer ownership to an existing member while Owner A owns another active world. Verify both memberships and activity log. | Exactly one canonical owner remains; previous owner becomes Author; transfer is logged. |
| WORLD-12 | Attempt to transfer to non-member/self or transfer when the current owner has no other active world. | Transfer is rejected and ownership stays unchanged. |
| WORLD-13 | Move a world to trash, attempt private/public/unlisted access, then restore it. | World and contents are hidden while trashed; owner can restore; restored world is Private; old unlisted token is revoked; publication flags remain as documented. |
| WORLD-14 | Attempt to trash the owner's last active world as owner and administrator. | Operation is rejected; owner retains at least one active world. |
| WORLD-15 | As owner, delete a world through its supported trash flow; inspect activity. | Action is logged and dependent content retained, not purged. |

## 5. Entry types, entries, discovery and tags

| ID | Scenario and steps | Expected result |
|---|---|---|
| TYPE-01 | Owner creates, edits and deletes an unused type in World A. | Changes are saved; only World A types change; deleted default types are not silently reseeded. |
| TYPE-02 | Attempt to create duplicate type names with case/spacing variants in the same world and same name in another world. | Case-insensitive duplicate is rejected within a world; identical type name is allowed in another world. |
| TYPE-03 | Reader, Author and non-member attempt to open/manage types; Administrator who is not owner also attempts. | Only the canonical world owner manages types. |
| TYPE-04 | Attempt to delete a type used by active or trashed entries/relationship constraints. | Delete is blocked with an explanatory message and useful link/context. |
| ENTRY-01 | Author creates an entry with valid name, summary, details, type and world. | Entry appears in its world; status defaults to Draft; dates/audit fields populate; details encode/render safely. |
| ENTRY-02 | Create entries with whitespace, too-short/too-long names, blank/too-short/too-long summaries, invalid type ID, and a type from another world. | Invalid inputs are rejected server-side; world/type tampering cannot create cross-world associations. |
| ENTRY-03 | Create names differing only by case/normalization in the same world/type and in a different type/world. | Duplicate is rejected only in the same world and type; retained trash names remain reserved. |
| ENTRY-04 | Edit an entry's name, summary, details, status and type. Reload and verify. | Valid changes persist; unauthorized fields cannot be changed through forged form data. |
| ENTRY-05 | Move entry between writable worlds, selecting a destination type. Try moving without write access or with invalid destination type. | Valid move succeeds only with access to both worlds; invalid moves fail; restricted related data behavior is explained and preserved. |
| ENTRY-06 | As Reader and uninvited user, directly POST edits/deletes or guess entry IDs. | Reader cannot change; non-member cannot read; no hidden action is available by bypassing the UI. |
| DISC-01 | Search by a unique name and summary word. Try `%`, `_`, backslash and mixed-case terms. | Matching results are correct; wildcard characters are treated as search text; no unexpected broad result. |
| DISC-02 | Combine world, entry-type, status and tag filters. Page forward/back and clear filters. | Filters remain consistent through paging; query string reflects the current selection; no entries from unauthorized worlds appear. |
| DISC-03 | Sort by name and newest; inspect first/last page and empty results. | Ordering is stable; paging has no duplicates/skips; empty/out-of-range page behavior is usable. |
| DISC-04 | Select active world and browse entries; switch active world; choose all-worlds view. | Choice persists as intended; all-worlds remains available; membership boundaries remain enforced. |
| TAG-01 | Add comma-separated tags with whitespace, duplicates and case variants. | Tags are trimmed, normalized and de-duplicated; display and filter behavior is consistent. |
| TAG-02 | Try too many tags, overlong/invalid tag names and empty separators. | Limits/validation are enforced; no malformed tag is stored. |
| TAG-03 | Browse world tag page and use a tag to filter entries. Repeat as Reader. | Usage counts are correct and only accessible-world tags appear; tag links retain the world filter. |
| TAG-04 | Edit/remove tags; inspect other entries using the same normalized tag. | Only the selected entry's assignments change; shared world tag remains while used elsewhere. |

## 6. Typed relationships and cross-links

| ID | Scenario and steps | Expected result |
|---|---|---|
| REL-01 | Owner creates a relationship type with inverse name and allowed source/target entry types. | Definition is scoped to World A and available only for permitted combinations. |
| REL-02 | Create a valid relationship between two different entries in World A. Inspect both entry detail pages. | Outgoing and incoming relationships appear with correct forward/inverse labels. |
| REL-03 | Try self-link, duplicate link, disallowed type pair, cross-world target, unknown type and tampered IDs. | Every invalid relationship is rejected; no cross-world names/data leak. |
| REL-04 | Reader/non-member attempts add/remove; Author removes a relationship. | Reader/non-member are denied; authorized Author removes only relationship in accessible world. |
| REL-05 | Try deleting a relationship type while retained relationships use it. | Delete is blocked until retained relationships are removed. |
| LINK-01 | Add valid `[[Entry Name]]` reference in details; render in private view. | Link resolves only within the same authorized world and goes to the intended entry. |
| LINK-02 | Try unknown, ambiguous, hostile, bracket-containing and cross-world link names. | Missing/ambiguous links are rendered safely; no foreign entry resolves; raw user text cannot inject markup or unsafe URLs. |

## 7. Notes, comments, notifications and live collaboration

| ID | Scenario and steps | Expected result |
|---|---|---|
| NOTE-01 | Author adds, edits if supported, and deletes notes on an entry. | Notes are stored against the correct entry and remain plain-text encoded. |
| NOTE-02 | Reader views notes and tries add/delete; Author tries modifying another world's note by ID. | Reader cannot change notes; cross-world tampering is denied. |
| NOTE-03 | Add notes up to the per-entry maximum, then attempt one more; remove a note and retry. | Limit message replaces add form at maximum; removal remains available; add works after space is freed. |
| COMMENT-01 | World member adds a comment; author deletes own comment; owner deletes another member's comment. | Comments appear to members only; permitted deletion works and is logged where specified. |
| COMMENT-02 | Non-member guesses entry/comment URL or submits a forged comment. | No comment content or access is exposed; state remains unchanged. |
| NOTIFY-01 | Trigger invitation received/accepted/declined and comment events. Inspect recipient notifications and mark read. | Correct recipient sees only their notifications; read state persists; events are not misattributed. |
| NOTIFY-02 | Remove a member or trash entry after a comment notification. | Comment notification disappears or is inaccessible after world access is lost/entry trashed. |
| LIVE-01 | Open the same authorized entry in two browsers as two world members. Add a comment in one. | Other viewer gets a live update without navigating; update fetch is authorized and uncached. |
| LIVE-02 | Edit entry while the second browser is viewing it. Type unsent text in a form before the update arrives. | Content refreshes as designed; unsent input is preserved; validation errors pause updates rather than losing form state. |
| LIVE-03 | Remove a viewer's membership, lock their account, log out, trash/move entry or trash world during a live session. | Subsequent private updates stop; inaccessible content is not delivered; connection is closed/reconciled. |
| LIVE-04 | Repeat live delivery across two app instances sharing the test database and Data Protection configuration, if available. | Authorized cross-instance delivery works; revocation blocks subsequent delivery. If no multi-instance environment, mark Blocked/N/A and record. |

## 8. Revisions, concurrency and recovery

| ID | Scenario and steps | Expected result |
|---|---|---|
| REV-01 | Create and edit an entry with and without a change note. Open Revision history. | Each create/edit produces a snapshot with correct actor/time/note; history requires Author/Owner. |
| REV-02 | Compare an earlier revision with current entry. | Differences are accurate and hostile text is displayed safely. |
| REV-03 | Restore an older revision. | Current content becomes the selected snapshot; restore creates a new revision and activity record rather than deleting history. |
| REV-04 | Attempt restore when restored name conflicts with another entry. | Restore is rejected without partial mutation. |
| REV-05 | Open edit form in two browser sessions. Save session A; then submit stale form from session B. | Session B gets a clear concurrency/reload message; newer save is not overwritten. |
| REV-06 | Reader, non-member, or user without access to a revision's recorded world requests history/compare/restore. | Access denied or not found without revealing snapshots. |

## 9. Entry media

| ID | Scenario and steps | Expected result |
|---|---|---|
| MEDIA-01 | Author uploads valid JPEG, PNG and WebP under 10 MB. View gallery and thumbnail. | Images are decoded/re-encoded, stored outside web root, and thumbnails render correctly. |
| MEDIA-02 | Upload file with wrong extension/type/signature, corrupt image, unsupported format, and file over 10 MB. | Upload rejected with useful validation; no file/record is left behind. |
| MEDIA-03 | Set and replace cover image; inspect card/detail/public behavior. | Exactly one cover per entry; replacement updates cover; thumbnails have expected dimensions. |
| MEDIA-04 | Reader tries upload/delete; uninvited user guesses private media route; Author in another world guesses media ID. | Unauthorized file access/change is denied/not found; no bytes or metadata leak. |
| MEDIA-05 | Publish an entry with media; access public image and thumbnail. Then unpublish entry/world or revoke unlisted token. | Only published and authorized public media is returned; revocation/unpublish hides file immediately. |
| MEDIA-06 | Trash and restore an entry containing media. | Media is hidden during trash and available again after restoration according to entry policy; record/file retention is consistent. |

## 10. Custom attributes, timeline, graph and consistency report

| ID | Scenario and steps | Expected result |
|---|---|---|
| STRUCT-01 | Owner opens a type's Attributes management. Create text, number, date, choice and entry-reference definitions. | Definitions are scoped to type/world; order and required flags persist; duplicate normalized names are rejected. |
| STRUCT-02 | Reader/Author/non-member/Administrator who is not owner tries managing definitions. | Only the world owner may manage definitions. |
| STRUCT-03 | Create/edit entry values: valid text, invariant decimal, leap-day ISO date, configured choice, active same-world entry reference. | Values validate and show on detail page in definition order. |
| STRUCT-04 | Submit invalid number locale/grouping, NaN, malformed date, invalid choice, cross-world/trashed/malformed entry reference, missing required value, overlong value. | Invalid values fail server-side with attribute-specific errors and are not partially saved. |
| STRUCT-05 | Change type/world on an entry that has values; delete definition with and without values. | Values stay associated with the right entry/type; unsafe move is rejected or handled explicitly; used definitions cannot be deleted. |
| STRUCT-06 | Publish entry with custom attributes and request public HTML and JSON; unpublish it or its world. | Only attributes on published entries appear; unpublished data is absent across every output. |
| TIME-01 | Enter partial and complete era/year/month/day values; clear them; enter invalid month/day. | Optional partial date accepted; month 1–12/day 1–31 enforced; values persist and render clearly. |
| TIME-02 | Open world timeline with multiple entries and partial dates. | Entries sort by era/year/month/day then name consistently; links open correct entries; empty state is useful. |
| GRAPH-01 | Open `/worlds/{worldId}/structure/graph.json` as Owner, Author and Reader. Compare nodes/edges with world entries and relationships. | JSON has expected shapes, no duplicates, and only that accessible world is included. |
| GRAPH-02 | Request graph for one entry using `?entryId=...`; try another-world ID and unauthorized world ID. | Neighborhood includes the entry and its directly related endpoints/edges only; no cross-world or unauthorized data leaks. |
| GRAPH-03 | Request graph without authentication or with invalid/trashed world/entry. | Denial/not-found behavior is appropriate; no stack trace or private data appears. |
| CONS-01 | Create known duplicate names where permitted by type scope, broken and ambiguous cross-links, and an old Draft in a disposable world. Open Consistency report. | Report lists applicable issues and links to the correct entries; it does not report unrelated worlds. |
| CONS-02 | Open report as Reader and non-member; resolve a broken link then reload. | Reader can view only member world's report; non-member is denied; resolved issue disappears. |

## 11. Publishing, public pages, API and CORS

Use a separate anonymous/private browser session for every public-output check. Include private entry names and unique sentinel strings in unpublished fields to make accidental leaks easy to detect.

| ID | Scenario and steps | Expected result |
|---|---|---|
| PUB-01 | Inspect a new world and entries before publishing. Open public gallery, guessed slug and API paths. | Defaults are Private/unpublished; anonymous paths return not found/empty gallery and disclose no private details. |
| PUB-02 | Owner publishes World A and selected entries of different statuses. Open gallery, world page, entry page and API. | Public world appears; only published entries appear; Draft/Canon/Retconned status does not gate publication. |
| PUB-03 | Leave related entry unpublished; inspect published entry links, relationships, tags, search, pagination and API. | Unpublished item and references to it are filtered out of every public surface. |
| PUB-04 | Unpublish entry then world. Reload pages/API and request prior media URLs. | Unpublished content disappears immediately; no-store headers present; media is no longer served. |
| PUB-05 | Set world Unlisted. Visit without token, with wrong token, correct share token, and gallery. | Only correct token grants access; wrong/missing token is not found; world is absent from gallery and carries noindex. |
| PUB-06 | Change Unlisted to Private/Public; try old token. | Token is revoked; old URL no longer grants access. |
| PUB-07 | Rename world after publication; inspect old/current slug and public links. | Stable slug behavior matches app design; no accidental duplicate slug or leak. |
| API-01 | Fetch `/openapi/v1.json`, public world, paged entries, individual entry, tags and relationships. | OpenAPI loads; responses are DTOs, correctly paged/filtered and contain no private fields. |
| API-02 | Test API query filters for search/type/tag and page boundaries. | Filters are applied within the target published world only; stable paging and empty results behave correctly. |
| API-03 | Configure allowed origin, call API from it and from unlisted/unknown origin; repeat with disallowed scheme/host. | CORS headers appear only for exact configured origin; no credentials are allowed through CORS. |
| API-04 | Check `Cache-Control` and robots metadata on public/private/unlisted responses and responses after visibility changes. | Responses are no-store as documented; unlisted pages are noindex; no secret token is written to app logs/screenshots. |
| API-05 | Attempt write methods against public API routes and inspect public Graph/attribute/relationship outputs. | Public interface is read-only and contains only published, same-world data. |

## 12. Profile, email, sessions and administration

| ID | Scenario and steps | Expected result |
|---|---|---|
| PROF-01 | Update display name with valid, trimmed, too-short/long and blank values. | Valid name persists and appears in navigation/owner labels; invalid values are rejected; login email unchanged. |
| PROF-02 | Change password with wrong current password, weak password, mismatch and valid values. | Invalid attempts show clear errors without echoing passwords; valid change refreshes current session and invalidates other sessions at stamp check. |
| PROF-03 | Change login email while SMTP disabled. | Feature explains unavailability and does not change current login. |
| EMAIL-01 | With local Mailpit configured, request email change and confirm correct link while signed in. | Mail captured locally; original login remains until confirmation; confirmed address becomes login and verified. |
| EMAIL-02 | Test expired, malformed, reused token, duplicate email, wrong signed-in account and password-change-invalidated token. | Invalid token/change is rejected, old email remains usable, errors do not reveal account secrets. |
| EMAIL-03 | Submit more than three requests within ten minutes. | HTTP 429 appears with retry guidance; requests work again after window. Do not stress production. |
| ADMIN-01 | Sign in as Admin; inspect dashboard, user list and world list. Repeat as normal User and world Owner. | Admin-only functions are restricted to Administrator role; world owner does not gain global admin controls. |
| ADMIN-02 | Lock/unlock a disposable account and change/remove a role. Test effects in another browser. | Changes apply within security-stamp interval; self-lock/self-role-removal guard works; actions are logged. |
| ADMIN-03 | Try administrative deletion/trash against the last world owned by an account. | Last-active-world protection holds; no orphaned data or inconsistent ownership. |
| ADMIN-04 | Inspect activity pages as world Owner and global Administrator. | Owner sees latest records for their own world only; Admin sees global recent records; credentials/email addresses are not logged. |

## 13. Theme, usability, accessibility and device layout

| ID | Scenario and steps | Expected result |
|---|---|---|
| UI-01 | Compare home, signed-in, public, Identity, profile and Admin pages to the design reference. | Warm cream canvas, serif headings, restrained coral actions, soft cream cards, fine borders and dark footer are consistent. |
| UI-02 | Inspect primary, secondary, outline, destructive, disabled, hover, active and link buttons. | No unexpected Bootstrap blue; text is legible; buttons retain recognizable states and consistent sizing. |
| UI-03 | Navigate all pages with keyboard only. | Logical focus order; visible contrasting focus ring; no keyboard trap; menus/forms/actions usable without pointer. |
| UI-04 | Check labels, validation messages, headings, landmarks, status announcements and image alt text using accessibility tree/screen reader. | Controls have meaningful accessible names; errors/status are announced; heading structure is coherent. |
| UI-05 | At phone/tablet/desktop sizes, inspect navigation, cards, tables, forms, galleries, pagers and action rows. | No horizontal overflow or clipped actions; controls wrap; text remains readable and target sizes usable. |
| UI-06 | Enable OS/browser reduced-motion preference and navigate cards/interactive areas. | Non-essential motion is reduced; no functionality depends on animation. |
| UI-07 | Submit validation errors on create/edit/profile/comment forms, then correct them. | Error summary and field messages are visible; no submitted non-secret data is unexpectedly lost. |

## 14. Operations and release checks

| ID | Scenario and steps | Expected result |
|---|---|---|
| OPS-01 | Request `/health` when app and configured database are available. | Health endpoint returns success; it reveals no credentials, connection strings or detailed diagnostics. |
| OPS-02 | Make repeated anonymous public/API requests from a test client until rate limit triggers. | Public-read limiter returns HTTP 429 and recovers after its window; normal browsing remains usable. |
| OPS-03 | Review application logs for startup, request failures, email failures and live-delivery failures. | Logs are structured and actionable, with no password, cookie, email confirmation token or unlisted share token. |
| OPS-04 | On a deployment-like test environment, review pending migrations, back up database, apply migrations explicitly, and verify migration history. | Correct target is confirmed before schema change; migration succeeds; app starts without requiring production startup migration. |
| OPS-05 | In a multi-instance deployment test, verify common database and Data Protection configuration; restart one node and verify sessions/hub access. | Cookies and revocation work across instances; protected keys are persistent; media storage is recognized as local-only unless shared/blob-backed. |
| OPS-06 | Run CI workflow from a clean branch/clone. | Restore, Release build and default tests pass; coverage artifact uploads; browser test omission is clearly understood. |
| OPS-07 | Run `dotnet test` from a clean clone without LocalDB/browser setup. | Default test suite passes; only explicitly opt-in SQL Server/browser tests are skipped. |

## 15. Exit criteria and defect handling

A feature is **Pass** only after its expected result is verified and evidence recorded. Record failed test ID, exact sanitized steps, expected/actual result, browser/device, account role and timestamp. Include screenshots only after checking they contain no secrets or personal data.

Before declaring the manual run complete:

- All applicable security/privacy and role tests pass; no cross-world or unpublished data leak is outstanding.
- Core account, world, entry, relationships/tags, notes/comments, publishing/API, media and recovery flows have been exercised.
- Every failure is fixed and retested, explicitly accepted with owner/risk, or tracked as a release blocker.
- Restore disposable test data or drop the disposable database; never include test credentials/tokens in the report.
- Record any unavailable SMTP, browser, Azure, multi-instance or LocalDB environment as **Blocked/N/A**, not as a pass.

### Execution summary

| Area | Passed | Failed | Blocked / N/A | Notes |
|---|---:|---:|---:|---|
| Application and identity |  |  |  |  |
| Worlds, roles and invitations |  |  |  |  |
| Entries, discovery, types and tags |  |  |  |  |
| Relationships, notes and comments |  |  |  |  |
| Collaboration, revisions and trash |  |  |  |  |
| Media and custom structure |  |  |  |  |
| Public site, API and CORS |  |  |  |  |
| Profile, email and administration |  |  |  |  |
| UX/accessibility and operations |  |  |  |  |
| **Total** |  |  |  |  |
