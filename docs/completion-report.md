# Completion report

Status date: 2026-12-22. Status: implemented and verified locally; production environment not verified.

## Repository

- Remote: `https://github.com/darel919/darels-project-blazor` (`origin`).
- `master` still holds the old application (`85d2c7a`). The rewrite is on `feature/rebuild-library-admin` (`2a08b15`, `48627b1`). Later fixes are uncommitted.

## What changed

- One .NET 11 Blazor application with static server rendering replaces the earlier Blazor app, the Next.js front end, the Elysia API and PocketBase.
- SQLite storage, a PocketBase importer, Rauthy OIDC sign-in, authoring and superadmin pages, an FFmpeg HLS pipeline, SEO output and Docker packaging.
- Feature-by-feature status is in `migration-matrix.md`.

## Runtime decisions

- Render mode: static server rendering only. No circuits, no WebAssembly. Public pages carry their content and metadata in the first response.
- ReadyToRun: off. Two runs on a 1-CPU development machine showed no meaningful startup gain and slower p95 (`deployment.md` section 17).
- Native AOT: not used and not evaluated.

## Data

- Import of the real exports into a throwaway database: 57 projects, 6 categories, 57 category links, 0 rejected, 0 missing category references, 0 missing masters or thumbnails on the Mac view of the media share. A second run skipped everything.
- Unmapped PocketBase fields `collectionId`, `collectionName` and the `upload_status` object are not needed by the new schema.
- The production database has not been created.
- Schema version 4 (`PRAGMA user_version`, `Data/MigrationScripts.cs`). The importer reads the `projects` and `categories` PocketBase exports only. No other collection was exported or imported.

## Descriptions

Project descriptions render Markdown through Markdig 1.8.0, the one dependency added for this. Raw HTML is escaped except `b`, `strong`, `i`, `em`, `u` and `br`. Links are limited to http, https, mailto and site-relative paths, and images become links.

## Storage and deployment

- VM-local volume `dp-data` holds the database, keys and encoding scratch space. Media stays on TrueNAS; the app reads and writes it over SMB (`setup.md`), at your request replacing the PRD's NFS volume.
- SMB support uses SMBLibrary 1.5.8.1 (LGPL-3.0-or-later), a second added dependency.
- Setup and user actions are in `deployment.md`. Set `PublicOrigin`, the Rauthy client values, the superadmin subject, the SMB server, share, folder and user, and the proxy network.
- SMB was tested against Samba in Docker, not against TrueNAS.

## Verification run

Environment: arm64 Mac, Docker Desktop, `mcr.microsoft.com/dotnet/sdk:11.0`. Test data is generated FFmpeg fixtures and a test OIDC provider.

```bash
docker run --rm -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:11.0 sh -c 'apt-get update && apt-get install -y ffmpeg && dotnet test --artifacts-path /tmp/artifacts'
docker build -t darels-project .
```

| Check | Result |
| --- | --- |
| `dotnet test` in the .NET 11 SDK container | 97 of 97 pass, including real FFmpeg encodes. Without FFmpeg the encode tests skip |
| Image build, including ffprobe, x264, x265, zscale and tonemap checks | Pass |
| Container: sign-in (test OIDC provider), upload, encode, publish, anonymous watch, playlist, segment, thumbnail, sitemap | Pass |
| Container restart, then database volume deleted and restored from the documented offline backup | Watch, playlist and thumbnail load |
| View counting: first load, repeat loads, parallel loads, HEAD, prefetch, bot, media requests | No duplicate counts |
| Container: raw watch HTML, HEAD and Range on a segment, YouTube ID redirect, anonymous API, unpublished project hidden everywhere, sign-out | Pass |
| Browser: play, seek, subtitle cue and audio track on generated HLS | Pass |
| NuGet vulnerability listing | None found |
| Browser checks at desktop and phone widths | Done for main public, manage and admin pages |

## Not verified

- Apple HLS conformance. `mediastreamvalidator` and `hlsreport` were not available, so conformance is not claimed.
- The real TrueNAS share (sign-in, permissions, speed, outage), Dokploy routing and real Rauthy sign-in.
- Benchmark on the x86 VM, segment serving and memory under conversion. No performance thresholds are set until there is a VM baseline.
- HDR output and HDR10+ detection against real HDR media. AC-3 passthrough to an AV receiver.
- Dark mode and keyboard use on every page.

## Decisions that differ from the PRD or remain open

- Uploaded originals are never deleted automatically, including one left behind if the process dies while recording an upload.
- The admin jobs page refreshes on a bounded timer. The upload page uses server-sent events.
- Media segment requests check mount and visibility on every request. The cost has not been measured.
- Data-protection keys are encrypted only when a certificate is configured.

- Open rows in `migration-matrix.md` still need a decision: the PWA manifest, profile page and home greeting (PR-25 to PR-27), the robots policy (LU-06, BG-19), folder watching (MG-17, ED-12), the JSON-LD fallback for empty descriptions (BG-11), search wording (BG-12), thumbnail cache lifetime (BG-14), a live Rauthy sign-out check (BG-17), the relative database path (BG-18) and playback-start reporting (BG-21).
- H.264, HEVC and SVT-AV1 use constant quality with a bitrate cap. The libaom and rav1e fallbacks use a target bitrate.

## Cutover and rollback

Follow `deployment.md`: back up, mount, import into a fresh database, review the reconciliation, test on staging, then switch routing. Keep the old system and the exports until you decide otherwise. Edits made in the new database after cutover do not flow back to PocketBase.
