# Migration matrix

This matrix maps every discovered behaviour of the old system to its location in the new Blazor/.NET application. It covers the previous Blazor app (`HEAD` at commit 85d2c7a), the Next.js app (`projects` at 46daa77), the Elysia backend (`dws-backend` at f4f6423), and HLSConverter (at a7f0357).

## How to read this

Status values:

- **Migrated**: the behaviour exists in the new code with the same intent.
- **Changed**: the behaviour exists in the new code, but it differs on purpose or by necessity. The row says how.
- **Not migrated**: the old behaviour has no counterpart in the new code.
- **Decision needed**: the parent must decide whether the row should be migrated or dropped.
- **Concurrent**: another worker is editing this area in the working tree. The description follows PRD section 8.4, 9.10, 9.12 or the upload UI contract. The parent must confirm the final state.

Verification column:

- `tests: <Name>` means a test in `tests/` covers the behaviour at unit level. Nothing else is claimed.
- `not verified` means no test in `tests/` covers the row. Code reading alone does not count as verification.

Evidence column:

- **O** (observed in code): read in the source file named in the row.
- **R** (verified at runtime): run in this session, on a scratch copy of the current working tree, in Development mode with an empty database and no sign-in configured. The check is described in section 12.
- **I** (inferred): a conclusion drawn from code without running it.

Paths in old-source columns: `HEAD:` means the Blazor app at 85d2c7a. `next:` means the Next.js app at 46daa77 under `src/`. `elysia:` means `dws-backend` at f4f6423 under `src/routes/projects/` unless the path is given. `hls:` means HLSConverter at a7f0357, file `app.mjs`.

No secrets, tokens, `.env` values, PocketBase record contents, or analytics IDs appear in this document.

## 1. Public pages and routes

| ID | Old behaviour | Old source | New location | Status | Verification | Evidence |
|---|---|---|---|---|---|---|
| PR-01 | Home lists all visible projects with no page size; newest first by default. Returns 404 when the list is empty. | `HEAD:Components/Pages/Home.razor`, `elysia:index.ts` (GET list, no `limit`) | `Components/Pages/Home.razor`, `Projects/ProjectListing.cs` | Changed: paged, 24 per page, newest first | not verified | O, R (`/` returns 200 on an empty database) |
| PR-02 | Oldest-first sort, remembered in a cookie named `sortPreference`. | `next:src/components/SortPreference.jsx` | `Components/Pages/Home.razor` with `?sort=oldest` | Changed: query parameter instead of cookie; the oldest view is `noindex` | not verified | O |
| PR-03 | Home is the page for `/`. | `HEAD:Components/Pages/Home.razor` | `Components/Pages/Home.razor` | Migrated | not verified | O, R |
| PR-04 | Out-of-range page numbers. | none in HEAD | `Components/Pages/Home.razor` returns 404 | Changed (new) | not verified | O |
| PR-05 | Database errors on the home page. | none in HEAD | `Components/Pages/Home.razor` returns 503 on `SqliteException` | Changed (new) | not verified | O |
| PR-06 | `/relativetime` is a second route for the home page. | `HEAD:Components/Pages/Home.razor` | `Components/Pages/RelativeTimeRedirect.razor` (301 to `/`) | Changed: redirect | not verified | O, R (`/relativetime` returns 301 to `/`) |
| PR-07 | Watch page loads an iframe from an external player host, keyed by `v`. | `HEAD:Components/Pages/Watch.razor` | `Components/Pages/WatchPage.razor`, `Components/Watch/WatchPlayer.razor`, `Components/Watch/VideoPlayer.razor` | Changed: native `<video>` with Video.js 10 for self-hosted, YouTube nocookie embed for YouTube sources | not verified | O, R (`/watch?v=x` returns 404) |
| PR-08 | Watch page for a YouTube-sourced record played through the external player. Elysia also offered a `/watch/ilink` redirect to YouTube. | `HEAD:Components/Pages/Watch.razor`, `elysia:index.ts` (`/watch/ilink`) | `Components/Watch/PlaybackSource.cs` (YouTube source) | Changed | not verified | O |
| PR-09 | "I have problem playing" link to YouTube, shown when `yt_vid_id` is set. | `HEAD:Components/Pages/Watch.razor` | `Components/Watch/WatchDetails.razor` | Migrated | not verified | O |
| PR-10 | Share button uses `navigator.share`, with an alert when it is unavailable. | `HEAD:Components/Pages/Watch.razor` | `Components/Watch/WatchDetails.razor`, `wwwroot/js/site.js` (share, then clipboard fallback) | Changed: clipboard fallback instead of alert | not verified | O |
| PR-11 | Watch page shows a recorded date. | `HEAD:Components/Pages/Watch.razor` | `Components/Watch/WatchDetails.razor` shows `CreatedAt` as "Recorded d MMMM yyyy" | Migrated, with a mismatch (see BG-10) | not verified | O |
| PR-12 | Views counted on watch, only when the request has an `intent` header, not from bots, with a 60 s cooldown per project. | `elysia:index.ts` (`/watch`) | `Projects/ViewCounter.cs`, `Components/Pages/WatchPage.razor` | Changed: header gate removed; GET only; bot regex `bot\|crawler\|spider\|crawling`; 60 s window is in memory per process | not verified | O |
| PR-13 | Related videos: same category first, then time and title overlap; top 8 are shuffled; at most 15 returned; an exclusive category returns only same-category items. | `elysia:recommendations.ts`, `HEAD:Components/Modules/RecommendationComp.razor` | `Projects/RecommendationService.cs`, `Projects/RecommendationScoring.cs` | Migrated for scoring (category 10; time 7/3/1 for under 24 h, 168 h, 720 h; title overlap). Changed: the old request header `requestid` is gone. Shuffle of the top 8: not checked | not verified | O |
| PR-14 | Categories list page. | `HEAD:Components/Pages/Categories.razor`, `elysia:categories.ts` | `Components/Pages/Categories.razor` | Migrated | not verified | O, R (`/categories` returns 200) |
| PR-15 | Category page by `id`. | `HEAD:Components/Pages/Category.razor`, `elysia:categories.ts` (`GET /category?id=`) | `Components/Pages/CategoryPage.razor` (hidden categories are `noindex`) | Migrated | not verified | O |
| PR-16 | Search page by `q`. Elysia `/search` matched `title ~ q` or `desc ~ q`, and required an `authorization` header, `x-app: dws-dp`, an origin, and a non-bot user agent. | `HEAD:Components/Pages/Search.razor`, `elysia:index.ts` (`/search`) | `Components/Pages/Search.razor`, `Projects/ProjectRows.cs` (`SearchText`), `Data/SqliteLike.cs` | Changed: header gate removed; search is `LIKE` over lowercased title and description | not verified | O, R (`/search?q=test` returns 200) |
| PR-17 | The search page text says results match "title or description". | `HEAD:Components/Pages/Search.razor` (old text) and new `Components/Pages/Search.razor` | `Projects/ProjectRows.cs` | Mismatch: `SearchText` covers only title and description. Parent to decide the wording or the index | not verified | O |
| PR-18 | Autocomplete: 250 ms debounce, calls `/dp/search?q=`. | `HEAD:Components/Modules/SearchModule.razor` | `Components/SearchSuggestEndpoint.cs` (`/api/search/suggest`, 8 results, 128 characters max), `Components/Layout/SearchBox.razor`, `wwwroot/js/site.js` (200 ms debounce) | Changed: route and debounce | not verified | O |
| PR-19 | Navigation link to `/weather`. No page exists for it. | `HEAD:Components/Layout/NavMenu.razor` | none | Not migrated: dead link in HEAD (I) | not verified | O, I |
| PR-20 | Error page at `/Error`. | `HEAD:Components/Pages/Error.razor` | `Components/Pages/Error.razor` | Migrated | not verified | O |
| PR-21 | Unknown paths show the framework default page. | HEAD | `Components/Pages/NotFoundPage.razor` at `/not-found` (status re-executed by `Hosting.cs`). Machine paths (`/api`, `/media`, `/watch/segment`, `/dp`, `/thumb`, `/health`) skip the HTML page | Changed (new) | not verified | O, R (`/nope` returns 404 `text/html`) |
| PR-22 | Not applicable in HEAD. | none | `Components/Pages/Unauthorized.razor` at `/unauthorized` | Changed (new) | not verified | O |
| PR-23 | Service-unavailable responses. | none in HEAD | `Components/Status/StatusPage.razor`, `Components/Status/ServiceUnavailable.razor`, `Media/ServiceUnavailableResult.cs` (`Retry-After: 30` on media endpoints) | Changed (new) | not verified | O |
| PR-24 | About page with static text. | `next:src/app/about/page.jsx` | `Components/Pages/About.razor` | Migrated | not verified | O |
| PR-25 | PWA web manifest. | `next:src/app/manifest.jsx` | none (searched) | Decision needed: not migrated | not verified | O |
| PR-26 | Profile page, gated by the `user-session` cookie. | `next:src/middleware.js` | none (searched) | Decision needed: not migrated | not verified | O |
| PR-27 | Time-of-day greeting for signed-in users on home. | `next:src/components/HomeGreetings.jsx` | none (searched) | Decision needed: not migrated | not verified | O |
| PR-28 | Home page health endpoint returned the text "Hello". | `next:src/app/health/route.js` | `Health/HealthEndpoints.cs` (`/health/live`, `/health/ready`, JSON) | Changed | not verified | O, R (both return 200 `application/json`) |
| PR-29 | Layout with Fluent UI components and a navigation menu. | `HEAD:Components/Layout/MainLayout.razor`, `HEAD:Components/Layout/NavMenu.razor`, `HEAD:Components/App.razor` | `Components/Layout/MainLayout.razor`, `Components/Layout/SiteHeader.razor`, `Components/Layout/SiteFooter.razor` | Changed: no Fluent UI reference found in new code; footer links to categories, the author's site, and the repository | not verified | O |
| PR-30 | Video metadata in the page head for search engines. | none in HEAD | `Components/Seo/PageMeta.razor`, `Components/Seo/VideoJsonLd.cs` | Changed (new). JSON-LD is emitted only when the description is not empty (see BG-11) | not verified | O |

## 2. Legacy URLs

| ID | Legacy URL or pattern | Old source | New location | Status | Verification | Evidence |
|---|---|---|---|---|---|---|
| LU-01 | `/dp/...` prefix. The old Blazor app, the Next.js client and HLSConverter's callback all use it. The source of `dws-backend` at f4f6423 mounts routes under `/projects`, so the deployed prefix is unverified. | `HEAD:Components/Modules/SearchModule.razor`, `hls:app.mjs` (`${BACKEND_URL}/dp/upload/jobUpdate`), `elysia:index.ts` | `Media/MediaEndpoints.cs` maps `/dp/watch/segment/{requested}` and `/dp/thumb` as aliases. Other `/dp` API routes are not migrated: the new app reads SQLite directly | Changed: media aliases kept; API routes dropped | not verified | O |
| LU-02 | `/watch/segment/{id}` returns the master playlist for a bare id, or the named file for `.ts` and `.m3u8`. | `elysia:index.ts` (`/watch/segment/:videoId`) | `Media/MediaEndpoints.cs` (`/watch/segment/{requested}`), `Media/MediaNames.cs` | Migrated | not verified | O |
| LU-03 | Legacy file names `{uuid}_master.m3u8`, `{uuid}_720p.m3u8`, and `.ts`, `.vtt`, `.m4s`, `.mp4` files beside them. | `hls:app.mjs` (output layout), `elysia:index.ts` | `Media/MediaNames.cs` (`LegacyExtensions`, 36-character UUID prefix), `Media/MediaStorage.cs` | Migrated. Export check: 57 of 57 project ids have UUID shape (count only, I) | not verified | O |
| LU-04 | `/thumb` with a fallback redirect to `/projects/thumbnails/{id}_720p.jpg`. Cache lifetime 3 days (259200 s). | `elysia:index.ts` (`/thumb`) | `Media/MediaEndpoints.cs` (`/thumb`, `/dp/thumb`), `Media/MediaResults.cs`, `Media/MediaStorage.cs` (`dpThumbnails/{id}.jpg`, then root `{id}_720p.jpg`) | Changed: public fallback is a redirect to `/placeholder.svg`; cache is 86400 s, which MediaResults applies to thumbnails too (I) | not verified | O, R (`/thumb?id=abc` returns 404 on an empty database) |
| LU-05 | `/sitemap.xml`: a static file generated daily from the API into `wwwroot/sitemap.xml`. | `HEAD:Components/Services/SitemapTask.cs`, `HEAD:wwwroot/sitemap.xml`, `next:src/app/sitemap.jsx` | `Seo/SeoEndpoints.cs`, `Seo/SitemapDocument.cs` (generated per request; 503 when storage is not mounted) | Changed: dynamic instead of generated file | not verified | O, R (`/sitemap.xml` returns 200 `application/xml`) |
| LU-06 | `/robots.txt`: none in HEAD. The Next.js app disallows all crawling. | `next:src/app/robots.jsx` | `Seo/SeoEndpoints.cs` disallows `/manage`, `/admin`, `/auth`, `/api`, `/search`; everything else is allowed | Changed: public pages are crawlable. Decision needed: confirm this policy | not verified | O, R (`/robots.txt` returns 200 `text/plain`) |
| LU-07 | `/watch?v=` where `v` is a YouTube id. | `HEAD:Components/Pages/Watch.razor` | `Components/Pages/WatchPage.razor` (`RedirectFromYouTubeIdAsync`, 301 to the project id) | Migrated | not verified | O (a test is not present) |
| LU-08 | `/category?id=`, `/search?q=`, `/categories`, `/` | HEAD pages | the same paths | Migrated | not verified | O, R (for `/`, `/categories`, `/search`) |
| LU-09 | `/manage/categories/edit` redirects to `/category?list=` in Next.js. The category page reads `id`, so the link is broken in the old app. | `next:src/app/manage/categories/edit/page.jsx` | `Components/Manage/Categories/CategoryEdit.razor` at `/manage/categories/edit?id=` | Not migrated as a redirect. Bug in the old app is not copied | not verified | O |

## 3. Authentication and authorization

| ID | Old behaviour | Old source | New location | Status | Verification | Evidence |
|---|---|---|---|---|---|---|
| AU-01 | Public reads show visible projects only. Hidden and archived projects return 404 to the public. | `next:src/app/watch/page.jsx` shows an `isHidden` badge; the old API visibility filter was not checked | `Projects/ProjectRows.cs` (`PublicPredicate`: not hidden, not archived, no hidden category, upload status `done`), `Media/MediaAccessGate.cs`, `Components/Pages/WatchPage.razor` | Changed: hidden content is no longer public | not verified | O |
| AU-02 | Author rights are required for management. The Next.js app checks only a cookie in middleware; the Elysia mutations check nothing. | `next:src/middleware.js`, `elysia:index.ts`, `elysia:categories.ts`, `elysia:upload.ts` | `Auth/AccessRules.cs`, `Auth/Policies.cs` (`Policies.Author`) | Migrated | tests: AuthorSubjectGrantsAuthorButNotSuperAdmin, EmailAndNameWithoutVerifiedIdentityGrantNothing | O |
| AU-03 | SuperAdmin for management: an environment variable `NEXT_PUBLIC_SUPERADMIN` compared with the provider id. | `next:src/middleware.js` | `Auth/Policies.cs` (`SuperAdminRole`, `SuperAdminSubjects`), `Auth/AccessRules.cs`, `Components/Admin/_Imports.razor` | Changed: role or issuer-and-subject lists | tests: SuperAdminRoleGrantsSuperAdminAndAuthorForRepeatedOrJsonArrayClaims | O |
| AU-04 | No issuer check. | `next:src/middleware.js` (I) | `Auth/AccessRules.cs`: a role or subject from another issuer grants nothing | Changed (new) | tests: SubjectOrRoleFromAnotherIssuerGrantsNothing | O |
| AU-05 | Return URL after sign-in. | `next:src/middleware.js` (I) | `Auth/LocalReturnUrl.cs`: only local paths; anything else falls back to `/` | Migrated | tests: ReturnUrlOutsideTheSiteFallsBackToHome | O |
| AU-06 | Not applicable in HEAD. | none | `Auth/AuthEndpointExtensions.cs`: login returns 503 "Sign-in is not configured" when `Auth:Authority` or `Auth:ClientId` is empty. `/manage` returned that text in the runtime check | Changed (new) | not verified | O, R |
| AU-07 | Sign-in is through the DWS account broker with Google. The PRD requires the existing Rauthy instance. | `next:src/middleware.js`, `elysia:src/routes/auth/index.ts`, `elysia:src/routes/auth/readme.md` | `Auth/OpenIdConnectSetup.cs`, `Auth/OpenIdConnectEvents.cs`, `docs/auth.md` | Changed, as the PRD requires | not verified | O |
| AU-08 | Not applicable. | none | `Auth/OpenIdConnectSetup.cs`: authorization code flow, PKCE on, issuer, audience and lifetime checked, `MapInboundClaims` off. The OIDC flow itself has no test | Changed (new) | not verified | O |
| AU-09 | Not applicable. | none | `Auth/OpenIdConnectEvents.cs`: the callback host must match `PublicOrigin`, otherwise 500 "Sign-in origin does not match PublicOrigin." | Changed (new) | not verified | O |
| AU-10 | Session cookie. | `next:src/middleware.js` (`user-session`) | `Auth/CookieSessionOptions.cs`: `__Host-dp.Auth`, HttpOnly, Secure, SameSite Lax, 8 h sliding (`Auth/AuthConstants.cs`) | Changed | not verified | O |
| AU-11 | Logout. | not inspected in the old apps | `Auth/AuthEndpointExtensions.cs`: `POST /auth/logout` with antiforgery, optional single sign-out. `SaveTokens` is off, so the id token may be missing for single sign-out (I) | Changed (new). Possible gap: sign-out may not send `id_token_hint` (I) | not verified | O, I |
| AU-12 | Mutations without authorization: `PUT` and `DELETE` on `/projects`, `POST`, `PUT`, `DELETE` on categories, `POST /upload`, `POST /upload/jobUpdate`, `POST /upload/jobCheck` (which deletes a record on error), `POST /thumb/upload` (raw write). | `elysia:index.ts`, `elysia:categories.ts`, `elysia:upload.ts` | `Processing/Jobs/JobEndpoints.cs`, `Processing/Jobs/ThumbnailEndpoints.cs`, `Components/Manage/`, `Components/Admin/` (all under Author or SuperAdmin) | Changed (security) | not verified | O |
| AU-13 | Elysia `/watch` and `/search` relied on request headers (`intent`, `x-app`, `authorization`, origin) and on user-agent checks. | `elysia:index.ts` | removed; see PR-12 and PR-16 | Changed (security) | not verified | O |
| AU-14 | Antiforgery on mutations. | none in HEAD | `Processing/Jobs/JobEndpoints.cs` (POST `/api/uploads` uses antiforgery) and the logout endpoint | Changed (new) | not verified | O |

## 4. Management and authoring pages

| ID | Old behaviour | Old source | New location | Status | Verification | Evidence |
|---|---|---|---|---|---|---|
| MG-01 | Management hub at `/manage`. | `next:src/app/manage/page.jsx` | `Components/Manage/ManageHub.razor` (Author) | Migrated | not verified | O, R (503 with unconfigured sign-in) |
| MG-02 | Content list. | `next:src/app/manage/content/page.jsx` | `Components/Manage/Content/ContentList.razor` at `/manage/content` | Migrated | not verified | O |
| MG-03 | Edit a project: title, description, creator, record date, YouTube id, categories, published toggle, thumbnail. | `next:src/app/manage/content/edit/page.jsx` | `Components/Manage/Content/ContentEdit.razor` at `/manage/content/edit?id=`, `Components/Manage/Content/ThumbnailReplace.razor` | Migrated. Record date is stored in `CreatedAt` (see BG-10) | not verified | O |
| MG-04 | Delete a project: hard delete via `DELETE /?v=`, which removes self-hosted files. The Next.js call does not match the Elysia route (`DELETE /projects?id=`). | `next:src/app/manage/content/edit/page.jsx`, `elysia:index.ts` (`DELETE`) | `Components/Manage/Content/ContentEdit.razor`: archive with a confirmation. Files are kept | Changed: archive only. The PRD forbids automatic deletion of source media | not verified | O |
| MG-05 | Replace the thumbnail. | `elysia:index.ts` (`/thumb/upload`, raw write), `next:src/app/manage/content/edit/page.jsx` | `Components/Manage/Content/ThumbnailReplace.razor`, `Processing/Jobs/ThumbnailEndpoints.cs` (PUT `/api/projects/{id}/thumbnail`: converted to JPEG by FFmpeg, long edge at most 1280, replaced atomically) | Changed | not verified | O |
| MG-06 | Category list, create, delete. Deleting a category deleted its videos, including self-hosted files. | `next:src/app/manage/categories/page.jsx`, `elysia:categories.ts` (DELETE) | `Components/Manage/Categories/CategoryList.razor` (create, reorder up and down, delete). Delete removes only the category, not its projects | Changed: no cascade delete. Decision needed: confirm | not verified | O |
| MG-07 | Category edit: title, description, hidden, exclusive. | `next:src/app/manage/categories/edit/page.jsx` | `Components/Manage/Categories/CategoryEdit.razor` at `/manage/categories/edit?id=` | Migrated | not verified | O |
| MG-08 | Upload page at `/manage/content/upload`. Calls `/store`, which is absent from the `dws-backend` source, then `/upload` by XHR, then `/thumb/upload`, and polls `/upload/jobCheck` every 500 ms. | `next:src/app/manage/content/upload/page.jsx` | `Components/Authoring/UploadPage.razor`, `wwwroot/js/upload/` (split from `upload.js`; largest module 163 lines), `Processing/Jobs/JobEndpoints.cs` | Changed. Split into modules under `wwwroot/js/upload/` | not verified | O |
| MG-09 | Upload file input accepts `video/*`. | `next:src/app/manage/content/upload/page.jsx` | `Components/Authoring/UploadPage.razor` accepts `.mp4,.m4v,.mov,.mkv,.webm`. The server accepts only `.mp4 .m4v .mov .mkv .webm` (`Processing/Jobs/UploadRules.cs`) | Fixed: the picker offers the same list the server accepts | not verified in a browser | O |
| MG-10 | Upload requires a title and a category. Category is one value. | `next:src/app/manage/content/upload/page.jsx` (I) | `Processing/Jobs/UploadRules.cs`: title 1 to `JobLimits.MaxTitleLength`; category required and must exist; creator and description optional; size above 0 and up to `EncodingSettings.MaxUploadBytes` (20 GiB) | Changed: record date is now required in the UI | tests: OversizedUploadIsRejectedBeforeAnyJobIsCreated (size rule only) | O |
| MG-11 | Upload creates a hidden draft project before the file arrives. | none (I) | `Processing/Jobs/JobEndpoints.cs` (POST `/api/uploads`: draft, `IsHidden` true, `UploadStatus` "draft") | Changed (new) | not verified | O |
| MG-12 | Upload body is streamed, with SHA-256, a size check, and no resume. | `next:src/app/manage/content/upload/page.jsx` (XHR) | `Processing/Jobs/JobEndpoints.cs` (PUT `/api/uploads/{jobId}/content`), `Processing/Jobs/UploadIntake.cs` (requires free space of at least 2 times the size) | Changed. Resume is not supported (I, from code). Parent to confirm | tests: DuplicateFinalizeIsRejected, ShortUploadFailsAndNeverQueues | O |
| MG-13 | Job status: upload and processing progress. Old states: pending, starting, converting, preparing, done, error. | `hls:app.mjs` (status callbacks) | `Processing/Jobs.cs` (states: Uploading, Uploaded, Probing, AwaitingOptions, Queued, Processing, Validating, Ready, Failed, CancelRequested, Canceled), `Processing/Jobs/JobEndpoints.cs` (GET `/api/jobs/events` as SSE, GET `/api/jobs/{id}`) | Changed | not verified | O |
| MG-14 | Not applicable in HEAD. | none | `Processing/Jobs/JobEndpoints.cs`: GET and POST `/api/jobs/{id}/options`, POST `/api/jobs/{id}/choices`, `/cancel`, `/retry` | Changed (new) | tests: CancelStopsAJobAwaitingOptionsAndBlocksSubmit, RecoveryStopsAtTheAttemptLimit | O |
| MG-15 | Not applicable in HEAD. | none | `Components/Admin/` at `/admin` (encoding settings), `/admin/jobs`, `/admin/audit`, `/admin/status` (SuperAdmin) | Changed (new) | not verified | O |
| MG-16 | Not applicable in HEAD. Encoding settings are stored as append-only versions with optimistic concurrency and rollback. | none | `Settings/SqliteSettingsStore.cs`, `Settings/SettingsValidator.cs`, `Settings/SqliteAuditLog.cs`, `Data/MigrationScripts.cs` (v2 triggers) | Changed (new) | not verified | O |
| MG-17 | Folder watcher: HLSConverter watched a directory, waited for writes to finish (`awaitWriteFinish` 5000 ms), and started 10 s after a file appeared. | `hls:app.mjs` (chokidar polling) | none. Ingest is by browser upload only | Decision needed: folder watch is dropped. The PRD asks for "relevant HLSConverter features" | not verified | O |
| MG-18 | Optional thumbnail in the upload form. A thumbnail chosen before the video is sent once the draft exists. | none | `Components/Authoring/UploadDetailsForm.razor` (`poster-file`), `wwwroot/js/upload/poster.js` (`PUT /api/projects/{id}/thumbnail`), `Processing/Jobs/ThumbnailEndpoints.cs` | Changed (new) | not verified | O |
| MG-19 | Per-project storage shown on the content edit page: originals, assets, legacy files and thumbnail. | none | `Components/Manage/Content/ContentEdit.razor` (`Inventory.Measure`), `Media/ProjectInventory.cs`. Empty when storage is not mounted | Changed (new) | not verified | O |

## 5. Data fields and import

| ID | Old field or behaviour | Old source | New location | Status | Verification | Evidence |
|---|---|---|---|---|---|---|
| DF-01 | Project fields `id`, `title`, `desc`, `creator`, `source` (youtube or selfhost), `yt_vid_id`, `yt_data`, `isHidden`, `upload_status`, `total_views`, `category` (relation), `created`, `updated`, `status`, `progress`. | PocketBase `dprojects_lib` (export at `/Users/darelisme/Downloads/57_dprojects_lib_records.json`, read only) | `Import/PocketBaseProjectMapper.cs`, `Data/MigrationScripts.cs` (v1 `projects`) | Migrated. Unmapped fields go to `extra_json` (I, `status` and `progress` are not used by the new code) | Throwaway-database import run (owner-reported): 57 projects imported, 0 rejected | O |
| DF-02 | Category fields `id`, `title`, `desc`, `isHidden`, `isExclusive`, `created`, `updated`. | PocketBase `dprojects_lib_category` (export at `/Users/darelisme/Downloads/6_dprojects_lib_category_records.json`, read only) | `Import/PocketBaseCategoryMapper.cs`, `Data/MigrationScripts.cs` (v1 `categories`, `project_categories`) | Migrated | not verified | O |
| DF-03 | Import rules: a record must be `youtube` or `selfhost`, and must have an `upload_status` object. | none | `Import/PocketBaseProjectMapper.cs` | Migrated | not verified | O |
| DF-04 | Export counts (counts only, no record content). Projects: 57 (38 youtube, 19 selfhost). 39 have `yt_vid_id`; one of them is a self-hosted record. All have `upload_status` done. None hidden. Every project has exactly one category. Categories: 6, of which 1 is hidden and 1 exclusive. No duplicate titles or YouTube ids. 4 projects have an empty `desc`. `yt_data` is present on 39 records. Dates have the form `YYYY-MM-DD HH:MM:SS.mmmZ`. | read-only export | used by `Import/ImportCommand.cs` | Confirmed by the throwaway-database import (owner-reported): 57 projects, 6 categories, 57 category links, 0 rejected | not re-run in this review | O |
| DF-05 | Import is one transaction. A dry run rolls back. Any rejected record rolls back the whole import. A re-run skips existing rows unless `--update-unedited` is set, which replaces only rows at version 1 whose origin is still `pocketbase`. Writes a report with `--report`. | none | `Import/ImportCommand.cs`, `Import/ImportArguments.cs`, `dpOnDotnet.dll import --projects <json> --categories <json> [--media-root <dir>] [--dry-run] [--report <file>] [--update-unedited]` | Migrated | Throwaway-database import run (owner-reported): dry run, then two imports | O |
| DF-06 | Media presence check during import: `{id}_master.m3u8` and thumbnails. | none | `Import/ImportMediaCheck.cs`. It uses a hard-coded `dpThumbnails` constant, not `Storage:ThumbnailsDirectory` (I, minor inconsistency) | Migrated | not verified | O |
| DF-07 | Relationships: project to category. | PocketBase relation | `project_categories` table (`Data/MigrationScripts.cs`) | Migrated | not verified | O |
| DF-08 | Database schema: `PRAGMA user_version` migrations. Version 1 is the core schema with `search_text` and `origin`. Version 2 adds settings and audit tables with append-only triggers. Version 3 adds the jobs table. Version 4 moves `extra_json.recordedAt` into `created_at` (BG-10). The app refuses a database whose version is higher than it supports. | none | `Data/Migrations.cs`, `Data/MigrationScripts.cs`, WAL mode | Changed (new) | not verified | O |

## 6. Media operations and HLS processing

These rows compare the new behaviour with HLSConverter (`hls:app.mjs`) and with the Elysia endpoints. PRD section 9.3 lists the confirmed issues in HLSConverter.

| ID | Old behaviour | Old source | New location | Status | Verification | Evidence |
|---|---|---|---|---|---|---|
| MO-01 | Segments and playlists served by filename, with `.ts` and `.m3u8`. | `elysia:index.ts` (`/watch/segment/:videoId`) | `Media/MediaEndpoints.cs`, `Media/MediaResults.cs` (segments `public, max-age=86400`; playlists `public, max-age=60`; private content `no-store`; byte ranges) | Changed: cache and range rules | not verified | O |
| MO-02 | Media for the new asset versions: `/media/{projectId}/{version}/{path}`. | none in HEAD | `Media/MediaEndpoints.cs`, `Media/MediaUrls` (in `Media/IMediaStorage.cs`) | Changed (new) | not verified | O |
| MO-03 | Input file moved into a shared `TEMP_DIR`, which is wiped as a whole on cleanup. (PRD 9.3 P0.) | `hls:app.mjs` | `Processing/Jobs/StorageLayout.cs`, `dp-staging` per job, 24 h retention (`JobsModule` `StagingRetentionHours`) | Changed: per-job staging; retention cleanup not verified | not verified | O |
| MO-04 | The normalized file was moved as the "original". (PRD 9.3 P0.) | `hls:app.mjs` | `dp-originals/{projectId}/{jobId}{ext}` keeps the untouched input | Changed | tests: PublishedRunKeepsTheOriginalAndSetsAssetVersion | O |
| MO-05 | Upload file names `DP_DIR/{content_id}{ext}`. | `elysia:upload.ts` | `dp-uploads` then `dp-originals/{projectId}/{jobId}{ext}` | Changed | not verified | O |
| MO-06 | Publish by moving the master into the uploads directory without an atomic step. (PRD 9.3.) | `hls:app.mjs` (`UPLOADED_MASTERS_DIR`) | `Processing/Jobs/AssetPublisher.cs`: `Directory.Move` from staging to `dp-assets/{projectId}/{version}`, a publish marker, then `SetAssetAsync` | Changed | tests: PublishedRunKeepsTheOriginalAndSetsAssetVersion | O |
| MO-07 | Crash recovery. None in HEAD. | none | `AssetPublisher.RecoverAsync`, `JobWorker` in `Processing/Jobs/JobsModule.cs` | Changed (new) | tests: RestartReconciliationRecoversInterruptedJobs | O |
| MO-08 | Thumbnail at 25% of duration, with a minimum of 1 s. The old crop is 1280 by 720 and is not orientation-aware. Thumbnail creation runs asynchronously and is not awaited. | `hls:app.mjs` | `Processing/Packaging/ThumbnailCommand.cs`, `Processing/Jobs/ThumbnailCreator.cs` (long edge at most 1280, orientation-aware; failure is a warning) | Changed | tests: ThumbnailTimestampUsesQuarterOfDurationWithinBounds (timestamp only). Crop and aspect ratio not verified | O |
| MO-09 | Outro chosen by orientation: landscape when the source is wider than tall, otherwise portrait. The outro is re-encoded at 18 Mbit. | `hls:app.mjs` (`concatVideos`) | `Processing/Packaging/OutroGraph.cs`, `Media/IMediaStorage.cs` (`OutroLandscape`, `OutroPortrait` under `dpProcessor/outro/`). `EncodingSettings.IncludeOutroByDefault` is true | Changed. The bitrate is in the Concurrent encoder area | tests: Original_audio_forces_the_outro_off_with_a_warning (partial) | O |
| MO-10 | Audio: channels 1 or 2 become stereo, 5.1 is forced to 6 channels, and only track 0 is used. | `hls:app.mjs` (`normalizeAudio`) | `Processing/Packaging/AudioCommand.cs`, `Processing/Packaging/AudioFilters.cs`, `Processing/AudioPlanning.cs`. `AudioModes`: Aac (default), Original, Ac3. Loudness normalization is off by default; target -16 LUFS | Changed: track choice is per plan, not fixed to track 0 | tests: Surround_track_offers_aac_ac3_and_original_and_plans_copy_with_a_stereo_fallback, Original_is_unavailable_with_a_reason_when_the_surround_codec_cannot_be_copied_into_hls | O |
| MO-11 | Copy branches map only audio track 0, with no video map. | `hls:app.mjs` | `Processing/Packaging/VideoCommand.cs` maps `0:{Video.Index}`; `AudioCommand.cs` maps `0:{SourceIndex}` | Changed | not verified | O |
| MO-12 | Renditions 360p at 1,000,000 bps, 480p at 2,400,000, 720p at 3,200,000, 1080p at 4,000,000. Frame rate above 30 multiplies the bitrate by 1.5. | `hls:app.mjs` | `Settings/EncodingSettings.cs` presets: 360p 800/900/1600 kbps, 480p 1400/1500/2800, 720p 2200/2400/4400, 1080p 2800/3000/6000 (min/target/max). 1440p and 2160p exist but are disabled. Frame-rate scaling is not found in the new code (not verified) | Changed. Concurrent: encoder settings | tests: Default_selection_offers_tiers_up_to_1080p_and_never_preselects_1440p_or_2160p, Sources_below_1080p_never_offer_1080p_by_landscape_or_portrait_display_size, Enabled_1440p_is_offered_for_a_large_source_but_never_preselected | O |
| MO-13 | Video encoder: `h264_mf` with `d3d11va` hardware acceleration, Windows only. (PRD 9.3.) | `hls:app.mjs` | `Processing/Packaging/VideoEncodeArgs.cs`: `libx264` for H.264, `libx265` for HEVC, `-preset medium`. No hardware path | Changed. Concurrent: codec choice | not verified | O |
| MO-14 | Codec choice: one fixed encoder. | `hls:app.mjs` | `Processing/EncodePlan.cs` (`VideoCodec` default `Compatible`), `Processing/EncodePlanner.cs`. HEVC and AV1 are off by default (`EnableHevc` and `EnableAv1` false). AV1 candidates are `libsvtav1`, `libaom-av1`, `librav1e` | Concurrent. Parent to confirm the default | tests: Hevc_and_av1_are_offered_only_when_enabled_and_their_encoder_exists, Missing_hevc_encoder_falls_back_to_h264_with_a_warning_only_when_configured | O |
| MO-15 | HDR: none. | none in HEAD | `Processing/Packaging/VideoFilters.cs` (zscale and tonemap chain), `Processing/EncodePlanner.cs` (HDR needs zscale and tonemap; libx265 for HDR output; `hevc_hdr_*` renditions). `EnableHdr` true; `HdrCheckedByDefault` false | Concurrent: HDR. Parent to confirm | tests: Hdr_choice_is_rejected_for_sdr_and_for_unverified_sources (passes). Hdr10_source_offers_hdr_and_plans_hevc_hdr_renditions_with_sdr_fallback passes (54 of 54 tests pass, run 2026-12-22; see CD-08). HdrRenditionCarriesMasteringDisplayAndLightLevelsInX265Units passes | O |
| MO-16 | HLS segment length: `-hls_time 3`. (PRD 9.3.) | `hls:app.mjs` (`segmentMp4ToHls`) | `Settings/EncodingSettings.cs` `SegmentSeconds` = 6, `Processing/Packaging/FfmpegArgs.cs`, keyframes forced at the segment boundary | Changed | tests: KeyframeAlignmentRejectsSegmentWithoutKeyframe | O |
| MO-17 | HLS playlist: `-hls_playlist_type vod` and `program_date_time`. | `hls:app.mjs` | `Processing/Packaging/FfmpegArgs.cs` (`-hls_playlist_type vod`, `independent_segments`, `-muxdelay 0`). fMP4 segments for HEVC, TS for H.264 | Changed | not verified | O |
| MO-18 | Master playlist: fixed landscape `RESOLUTION`, no `CODECS`, `BANDWIDTH` = round(bitrate × 1.25). (PRD 9.3.) | `hls:app.mjs` | `Processing/Packaging/MasterPlaylist.cs`: measured bandwidth; SDR H.264 listed first | Changed | tests: MasterPlaylistListsSdrH264FirstWithMeasuredBandwidth | O |
| MO-19 | Subtitles: `-map 0:s:${idx}` uses the absolute index as an ordinal. WebVTT with a NOTE line and a subtitle playlist. Master playlist points at `.vtt` directly. (PRD 9.3.) | `hls:app.mjs` | `Processing/Packaging/SubtitleCommand.cs` (`-map 0:{SourceIndex}`, `-c:s webvtt`), `Processing/Packaging/MediaPlaylist.cs`. Text subtitle codecs only (`subrip`, `ass`, `ssa`, `mov_text`, `webvtt`, `text`) | Changed | tests: WebVttTimestampMapUsesMeasuredStart (partial) | O |
| MO-20 | Shell strings run through a shell. (PRD 9.3.) | `hls:app.mjs` | `Processing/ProcessRunner.cs`: argument arrays, no shell. `-progress pipe:1`, `-nostdin`, `-protocol_whitelist file,pipe` (`Processing/Packaging/FfmpegArgs.cs`) | Changed | tests: ProgressParsesOutTimeMicroseconds (parsing only) | O |
| MO-21 | Rotated and portrait sources. Old output keeps landscape dimensions. | `hls:app.mjs` | `Processing/ProbeParser.cs` (display matrix); `Processing/EncodePlanner.cs` keeps portrait dimensions | Changed | tests: Display_matrix_rotation_swaps_display_dimensions_and_marks_portrait, ProbeReportDetectsRotationSideData, Portrait_and_rotated_sources_keep_portrait_dimensions_for_the_1080p_tier, PortraitVideoCommandMapsAbsoluteStreamAndKeepsPlannedSize | O |
| MO-22 | Attached pictures are not video streams. Stream indexes stay absolute. | none in HEAD | `Processing/ProbeParser.cs` | Changed (new) | tests: Attached_pictures_are_not_video_and_stream_indexes_stay_absolute | O |
| MO-23 | Upscaling is not allowed. | none in HEAD | `Processing/EncodePlanner.cs` | Changed (new) | tests: PlanRejectsRenditionThatWouldUpscale, Plan_rejects_outputs_that_would_upscale_and_empty_selections | O |
| MO-24 | Variable frame rate: not detected. | none in HEAD | `Processing/ProbeParser.cs` (average and real rates differ by more than 1%) | Changed (new) | tests: Variable_frame_rate_is_detected_when_average_and_real_rates_differ_by_over_one_percent | O |
| MO-25 | Audio-only files are rejected. | none in HEAD | `Processing/ProbeParser.cs` | Changed (new) | tests: Audio_only_file_is_rejected_as_unsupported | O |
| MO-26 | HDR detection needs transfer evidence. BT.2020 primaries alone are not HDR. | none in HEAD | `Processing/HdrMetadataParser.cs`, `Processing/ProbeParser.cs` | Changed (new) | tests: Hdr_needs_transfer_evidence_and_bt2020_primaries_alone_are_not_hdr, Mastering_display_and_light_level_side_data_convert_to_st2086_code_values | O |
| MO-27 | Accepted input types: `mp4, mov, mkv, avi, wmv, flv, webm, m4v, mpeg, mpg, ts, m2ts`. | `hls:app.mjs` (`SUPPORTED_EXTENSIONS`) | `Processing/Jobs/UploadRules.cs`: `.mp4 .m4v .mov .mkv .webm`. `avi`, `wmv`, `flv`, `mpeg`, `mpg`, `ts`, `m2ts` are not accepted | Changed: narrower list. Decision needed: PRD 9.9 defines intake compatibility, so parent to confirm | not verified | O |
| MO-28 | Free-space check. None in HEAD. | none | `Processing/Jobs/UploadIntake.cs` (at least 2 times the size); `Storage:MinimumFreeBytes` default 2 GiB (`Media/IMediaStorage.cs`) | Changed (new) | not verified | O |
| MO-29 | Thumbnail upload with no authorization and raw write. | `elysia:upload.ts` / `elysia:index.ts` (`/thumb/upload`) | `Processing/Jobs/ThumbnailEndpoints.cs` | Changed (security) | not verified | O |
| MO-30 | Temporary output and log retention. None. | none in HEAD | `Processing/Jobs/StorageLayout.cs`, `Processing/Jobs/JobPipeline.cs` (validation before publish) | Changed (new) | not verified | O |
| MO-31 | Staging size and timeout. None. | none in HEAD | `Processing/Jobs/JobsModule.cs`: `ConcurrentJobs` 1; `JobTimeoutMinutes` 720 | Changed (new) | not verified | O |
| MO-32 | Storage writability probe. None in HEAD. | none | `Media/StorageProbe.cs` writes a `.write-probe-*.tmp` file in `dp-uploads` when its 5-second cache expires. Callers include `/health/ready`, the watch page, upload intake and the admin status page. Known gap in `docs/agents/gaps.md` | Changed (new). Known gap | not verified | O |
| MO-33 | Playback error reports from the watch page | none in HEAD | `Media/PlaybackErrorEndpoint.cs` (`POST /api/playback-errors`, anonymous, log only), `wwwroot/js/playback-errors.js` | Changed (new). One shared limiter: 30 per minute for all clients. No playback start signal | not verified | O |
| MO-34 | HDR10+ dynamic metadata (SMPTE 2094-40) | none in HEAD | `Processing/ProbeParser.cs` (`HasHdr10PlusMetadata`), `Processing/EncodePlanner.cs` (warning: dynamic metadata is dropped on re-encode) | Changed (new) | tests: detection in ProbeParserTests; the warning itself is not tested | O |

## 7. Concurrently-edited areas

The other worker is editing these areas now. The descriptions follow the PRD. The parent must confirm each one before the final handoff.

| ID | Area | PRD section | Working-tree location | Current state | Parent action | Verification |
|---|---|---|---|---|---|---|
| CE-01 | Codec choice | 9.10 | `Processing/EncodePlan.cs`, `Processing/EncodePlanner.cs`, `Processing/VideoEncoders.cs` | H.264 is the compatible default. HEVC and AV1 are disabled by default | Confirm the default codec and the availability rules | tests: Hevc_and_av1_are_offered_only_when_enabled_and_their_encoder_exists (passes) |
| CE-02 | Encoder settings | 9.5, 9.10 | `Settings/EncodingSettings.cs`, `Processing/Packaging/VideoEncodeArgs.cs` | Presets and bitrates differ from HLSConverter. Segment length is 6 s | Confirm the presets and bitrates | not verified for encoded output |
| CE-03 | HDR | 9.12 | `Processing/Packaging/VideoFilters.cs`, `Processing/EncodePlanner.cs`, `Processing/HdrMetadataParser.cs` | Was failing: expected first rendition `h264_1080p`, got `hevc_hdr_1080p`. Passing now (run 2026-12-22) | None | 54 of 54 tests pass (run 2026-12-22) |
| CE-04 | Upload UI | 8.3 | `wwwroot/js/upload/`, `Components/Authoring/UploadPage.razor` | Accept list matches the server (MG-09). No JavaScript tests exist | Add a browser check | not verified |

## 8. External dependencies

| ID | Dependency | Old use | New use | Status | Verification | Evidence |
|---|---|---|---|---|---|---|
| ED-01 | Google Analytics (GA4) | hard-coded in `HEAD:Components/App.razor` | `Analytics:MeasurementId` in configuration. The CSP is widened only when the value is set (`Hosting.cs`). Script in `wwwroot/js/analytics.js` | Changed: configuration | not verified | O |
| ED-02 | External player host (iframe) | `HEAD:Components/Pages/Watch.razor` | removed | Changed | not verified | O |
| ED-03 | YouTube | iframe and external link | `youtube-nocookie.com` embed; `i.ytimg.com` images (CSP `img-src`) | Changed | not verified | O |
| ED-04 | Rauthy (OIDC) | not used by the old app | `Auth/`, `docs/auth.md` | Changed, as the PRD requires | not verified | O |
| ED-05 | DWS account broker with Google | `next:src/middleware.js` | removed | Changed | not verified | O |
| ED-06 | PocketBase | data store for the old backend | SQLite (`Data/`), read only during import | Changed | not verified | O |
| ED-07 | Elysia on Bun | old API | removed. The PRD says the runtime does not require Bun or Elysia | Changed | not verified | O |
| ED-08 | FFmpeg and FFprobe | HLSConverter, run through shell strings | `Processing/ProcessRunner.cs` with `Processing:FfmpegPath` and `Processing:FfprobePath`. The Dockerfile installs FFmpeg by apt | Changed | not verified in a container. Local FFmpeg is at `/opt/homebrew/bin` | O |
| ED-09 | hls.js | `next:src/components/Player.jsx` | Video.js 10 with its bundled hls.js, self-hosted in `wwwroot/lib/videojs/` with its license | Changed | not verified | O |
| ED-10 | artplayer | `next:src/components/Player.jsx` | removed. Video.js 10 replaces it because ArtPlayer controls are not keyboard focusable. Video.js needs inline styles, so only the two player pages allow them in the CSP | Changed | not verified | O |
| ED-11 | Fluent UI | `HEAD:Components/App.razor`, `HEAD:Components/Layout/MainLayout.razor`, `HEAD:Components/Modules/RecommendationComp.razor` | removed | Changed | not verified | O |
| ED-12 | chokidar (folder watcher) | `hls:app.mjs` | removed (see MG-17) | Decision needed | not verified | O |
| ED-13 | Hard-coded LAN address and public API host in HEAD | `HEAD:Components/Pages/*` | removed; the new app uses `PublicOrigin` | Changed | not verified | O |

## 9. Configuration keys and deployment

| ID | Key or behaviour | Source | Status | Verification | Evidence |
|---|---|---|---|---|---|
| CD-01 | `PublicOrigin` (no value in `appsettings.json`; required in Production, where startup fails when it is empty; otherwise `http://localhost:8080`; `appsettings.Development.json` sets `http://localhost:5124`) | `Seo/PublicOrigin.cs`, `Seo/SeoServiceCollectionExtensions.cs`, `appsettings.json` | Migrated | not verified | O, R |
| CD-02 | `Database:Path` (default `.data/dp.db`) is resolved with `Path.GetFullPath` from the working directory. It is not resolved from the content root. | `Data/Database.cs` | Migrated | not verified | O |
| CD-03 | `Storage:Root` (default `.data/media`), `Storage:SentinelFile` (default empty), `Storage:MinimumFreeBytes` (default 2 GiB) | `Media/IMediaStorage.cs`, `Media/MediaStorage.cs` | Migrated. The app starts when the root is missing and media endpoints return 503; storage paths are resolved on use, and the sweeper skips while unmounted | verified at runtime (R) before this change; the start-up behaviour is covered by `StorageLayoutTests` | O, R |
| CD-04 | `Processing:FfmpegPath`, `Processing:FfprobePath` (defaults `ffmpeg`, `ffprobe`) | `Processing/ProcessRunner.cs` | Migrated | not verified | O |
| CD-05 | `DataProtection:KeysPath` (default `.data/keys`) and application name `dpOnDotnet` | `Auth/DataProtectionRegistration.cs` | Migrated. At runtime the log warned: "No XML encryptor configured. Key ... may be persisted to storage in unencrypted form." Open risk: keys are unencrypted in every environment (BG-16) | R | O, R |
| CD-06 | `Auth:Authority`, `Auth:ClientId`, `Auth:ClientSecret`, `Auth:Scopes` (default `openid profile email`), `Auth:RoleClaim` (default `roles`), `Auth:SuperAdminRole`, `Auth:AuthorRole`, `Auth:SuperAdminSubjects`, `Auth:AuthorSubjects` (entries as `issuer\|subject`), `Auth:RequireHttpsMetadata` (default true), `Auth:SingleSignOut` (default false) | `Auth/Policies.cs`, `Auth/AuthOptionsExtensions.cs`, `appsettings.json` | Migrated | not verified | O |
| CD-07 | `Analytics:MeasurementId` (empty by default) | `Hosting.cs` | Changed | not verified | O |
| CD-08 | Tests: 97 of 97 pass in the SDK container. The `'''` that once stood in `tests/dpOnDotnet.Tests/ProbeParserTests.cs` is gone. Run on 2026-12-22 in a scratch copy with dotnet 11.0.101 | test project | Resolved | O, R (scratch copy) |
| CD-09 | Main project builds in Release with 0 warnings and 0 errors on a scratch copy of the current working tree | `dpOnDotnet.csproj` | Migrated | R | R |
| CD-10 | Health: `/health/live` and `/health/ready` (503 when the database or storage is not ready). `healthcheck` command for the Dockerfile `HEALTHCHECK` (default `http://127.0.0.1:8080/health/ready`) | `Health/HealthEndpoints.cs`, `HealthProbe.cs`, `Dockerfile` | Migrated | R (live and ready both return 200 locally) | O, R |
| CD-11 | Dockerfile: multi-stage; SDK image `mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION}` (default 11.0); runtime `aspnet:11.0`; `ASPNETCORE_HTTP_PORTS=8080`; `Database__Path=/app/data/dp.db`; `DataProtection__KeysPath=/app/data/keys`; `Storage__Root=/app/storage`; runs as `app`; build fails unless `ffprobe` runs and FFmpeg has `libx264` and `libx265` | `Dockerfile` | Migrated | not verified: image not built in this review | O |
| CD-12 | Proxy trust: `Proxy:KnownProxies` and `Proxy:KnownNetworks` (empty arrays by default) | `Hosting.cs` | Migrated | not verified | O |
| CD-13 | Security headers: CSP `default-src 'self'`, `frame-src https://www.youtube-nocookie.com`, `img-src` includes `https://i.ytimg.com`, `frame-ancestors 'self'`, `X-Frame-Options SAMEORIGIN`, `nosniff`, `Referrer-Policy strict-origin-when-cross-origin`. HSTS and the exception handler outside Development | `Hosting.cs` | Changed (new) | R (headers seen on `/manage`) | O, R |
| CD-14 | Development profile: `https://localhost:7117` and `http://localhost:5124`, environment `Development` | `Properties/launchSettings.json` | Migrated | R | O, R |

## 10. Known bugs and gaps

These items come from the old system (HLSConverter, Next.js, Elysia) and from the new code. Each item has a current status.

| ID | Item | Where | Status |
|---|---|---|---|
| BG-01 | Shared `TEMP_DIR` is wiped as a whole (PRD 9.3 P0) | `hls:app.mjs` | Fixed in new code (MO-03). Retention cleanup not verified |
| BG-02 | Normalized file moved as the original (PRD 9.3 P0) | `hls:app.mjs` | Fixed in new code (MO-04) |
| BG-03 | Absolute subtitle index used as an ordinal (PRD 9.3) | `hls:app.mjs` | Fixed in new code (MO-19). Not verified with a real subtitled file |
| BG-04 | Copy branch maps only audio track 0 and no video (PRD 9.3) | `hls:app.mjs` | Fixed in new code (MO-11). Not verified |
| BG-05 | Windows-only encoder `h264_mf` with `d3d11va` (PRD 9.3) | `hls:app.mjs` | Fixed in new code (MO-13) |
| BG-06 | Fixed landscape `RESOLUTION` and no `CODECS` (PRD 9.3) | `hls:app.mjs` | Fixed in new code (MO-18) |
| BG-07 | `-hls_time 3` (PRD 9.3) | `hls:app.mjs` | Changed to 6 s (MO-16) |
| BG-08 | Non-atomic publish (PRD 9.3) | `hls:app.mjs` | Fixed in new code (MO-06) |
| BG-09 | Old Next.js upload calls `/store`, which is absent from the `dws-backend` source. Old Next.js delete calls `DELETE /?v=`, which does not match `DELETE /projects?id=` in the backend. Old Next.js category edit redirects to `/category?list=`, which is the wrong parameter | `next:src/app/manage/...`, `elysia:index.ts` | Not copied. Recorded here as old-system defects |
| BG-10 | Record date. The upload form stores "Record date" in `extra_json.recordedAt`, but the watch page, sitemap and edit form use `CreatedAt`, which is the upload time for new uploads (I, from `Processing/Jobs/UploadIntake.cs`). The two dates can disagree | `Processing/Jobs/UploadIntake.cs`, `Components/Watch/WatchDetails.razor`, `Components/Manage/Content/ContentEdit.razor` | Fixed. `projects.created_at` is the only record date, stored as UTC midnight of the calendar date. Migration 4 moves `extra_json.recordedAt` into it and removes the key |
| BG-11 | JSON-LD is omitted when the description is empty. Four of 57 export records have an empty `desc` | `Components/Pages/WatchPage.razor`, `Seo/VideoJsonLd.cs` | Open. Parent to decide the fallback text |
| BG-12 | Search copy says "title or description". The index covers only title and description | `Components/Pages/Search.razor`, `Projects/ProjectRows.cs` | Open (PR-17) |
| BG-13 | Upload picker accepted `.ts`, which the server rejects | `Components/Authoring/UploadPage.razor`, `Processing/Jobs/UploadRules.cs` | Fixed (MG-09) |
| BG-14 | Thumbnail cache lifetime fell from 3 days to 1 day (I) | `Media/MediaResults.cs` | Open. Parent to decide |
| BG-15 | `StorageProbe` writes a file when its 5-second cache expires, including on `/health/ready` | `Media/StorageProbe.cs` | Known gap (MO-32) |
| BG-16 | Data protection keys are written without encryption in every environment. The runtime warned about this in Development | `Auth/DataProtectionRegistration.cs` | Open. Documented in `docs/deployment.md` section 11.1 |
| BG-17 | Sign-out: `SaveTokens` is off, but the ID token is stored explicitly and sent as `id_token_hint` (O) | `Auth/OpenIdConnectEvents.cs` | Open. Needs a live check against Rauthy |
| BG-18 | Database path is relative to the working directory, but storage and data-protection paths are relative to the content root. Running from another directory changes where data lands | `Data/Database.cs`, `Media/MediaStorage.cs`, `Auth/DataProtectionRegistration.cs` | Open. Parent to decide |
| BG-19 | Robots policy changed from "disallow all" to "allow public pages" | `next:src/app/robots.jsx`, `Seo/SeoEndpoints.cs` | Decision needed (LU-06) |
| BG-21 | Playback error listener binds once to the first `hlsjs-video` element and there is no playback start signal | `wwwroot/js/playback-errors.js` | Open. Not checked in a browser |

## 11. Requirements in PRD section 3 and not yet covered by a migration row

- Import tool: DF-05 and DF-06 are the code. The owner reports a throwaway-database run of the real exports (DF-04, DF-05).
- Backup and restore (PRD 10.3): `docs/deployment.md` section 11. The app takes no backups. `Backup:Directory` only feeds the admin Status page. Restore was rehearsed once in a local container (`completion-report.md`).
- SMB and TrueNAS topology (PRD 11, built over SMB instead of an NFS volume): see `docs/deployment.md` and `docs/setup.md`. Not verified here.
- Dokploy and Docker deployment (PRD 13): see `docs/deployment.md`. The image was not built in this review.

## 12. Verification history

The checks below ran in an earlier session on a scratch copy of the working tree at that time. The 2026-12-22 review re-read the code for the rows that changed. It also ran the test suite (54 of 54 pass at that time) and a Release build (0 warnings, 0 errors) in a scratch copy, using dotnet 11.0.101 from `~/Documents/Development/SDK`. No Docker build or runtime check was run.

Method: a snapshot of the current working tree was copied to the session scratch directory (not into the repository). The copy excluded `.git`, `bin`, `obj` and `.data`. Nothing in the repository was changed by this step.

- Runtime, Development profile, empty database, no sign-in configured (`/manage` returned "Sign-in is not configured"). Required setup: create the media root directory first (CD-03). Results:
  - `/health/live`, `/health/ready`: 200 `application/json`.
  - `/`, `/categories`, `/search?q=test`: 200 `text/html`.
  - `/sitemap.xml`: 200 `application/xml`. `/robots.txt`: 200 `text/plain`.
  - `/watch?v=x`: 404. `/thumb?id=abc`: 404. `/nope`: 404.
  - `/manage`, `/admin`, `/api/jobs/x`: 503 with the sign-in message.
  - `/relativetime`: 301 to `/`.
- Build: `dotnet build dpOnDotnet.csproj -c Release` on the copy: 0 warnings, 0 errors.
- Tests (superseded by CD-08): at that time the Docker command in the README failed to compile the test project. With the single `'''` to `"""` change in the scratch copy only, 43 tests ran: 42 passed, 1 failed (CE-03).

Not run: a Docker image build, a real upload and encode, playback in a browser, OIDC sign-in against Rauthy, and backup or restore. The owner ran the import command against a throwaway database (DF-04, DF-05).
