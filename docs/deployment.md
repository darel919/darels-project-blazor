# Deployment

Target: Dokploy running in a VM hosted on TrueNAS, with the application in a single Docker container. Existing media stays on TrueNAS, and the app reads and writes it over SMB with its own user. There is no media volume. SQLite and ASP.NET data-protection keys stay on persistent storage local to the VM.

Files this document describes: `Dockerfile`, `.dockerignore`, `.env.example`, `appsettings.json`, `scripts/benchmark.sh`.

For a short checklist of what to set up, see [setup.md](setup.md).

## Verification status

The image build and the container flow were run locally on a development Mac. Nothing was run on TrueNAS, Dokploy, Rauthy or the deployment VM.

| Item | Status |
| --- | --- |
| Image contents and configuration keys | Checked against the repository files listed above |
| `docker build`, container start, health endpoints | Passed locally with a test OIDC provider |
| SMB storage | Tested against a Samba server in Docker: first-start import, legacy playback, upload, encode, publish, range requests, a 200 MB file, server restart, outage and a hung server |
| TrueNAS SMB share, user permissions and speed | Unverified until run against the real TrueNAS |
| Dokploy routing, TLS, forwarded headers | Unverified until run on the real Dokploy instance |
| Rauthy OIDC login and logout | Unverified until tested against the real Rauthy client |
| Tests | See `completion-report.md` |
| Import of the PocketBase exports | Run into a throwaway database: 57 projects, 6 categories, 57 category links, 0 rejected, 0 missing master files or thumbnails. A second import skipped every row |
| SQLite backup and restore | The offline copy in section 11.2 was rehearsed locally: delete the database volume, restore, reload |
| ReadyToRun benchmark numbers | Measured on a development machine only (section 17); not yet on the deployment VM |

Do not treat an item marked unverified as working because it is written here.

## Prerequisites before cutover

- The source commit to deploy, and the image built from it (about 1 GB).
- Free space on the VM for the image, its build cache and the database volume: allow 10 GB.
- Free space on the media share of at least the size of the next upload several times over, above `Storage__MinimumFreeBytes` (2 GiB by default).

## 1. Topology

```text
Browser
  -> Dokploy / Traefik (TLS termination)
  -> app container :8080 (plain HTTP inside the Docker network)
       -> TrueNAS SMB share, port 445

VM-local Docker volume dp-data -> /app/data
  dp.db (SQLite, WAL), keys/ (ASP.NET data protection), work/ (uploads and encoding)

TrueNAS share
  legacy HLS files, thumbnails, dp-assets, dp-originals
```

The database stays on the VM's own disk. SQLite locking on network filesystems is unsafe.

Uploads and FFmpeg work happen in `/app/data/work`. Finished originals, streams and thumbnails are then copied to the share under a temporary name and renamed, so a dropped connection leaves no half-written file under its final name.

## 2. Image

`Dockerfile` is a multi-stage build:

- Build stage: `mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION}` (`DOTNET_VERSION` defaults to `11.0`), restores and publishes for `$TARGETARCH`, with `PublishReadyToRun` controlled by the `READY_TO_RUN` build argument (default `false`).
- Final stage: `mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION}` plus FFmpeg from the distribution packages.
- Runs as the image's non-root `app` user, listens on `ASPNETCORE_HTTP_PORTS=8080`, and includes a `HEALTHCHECK`.

At build, the Dockerfile fails unless `ffprobe` runs and FFmpeg includes the `libx264` and `libx265` encoders. It also fails unless the `zscale` and `tonemap` filters that HDR sources need are present.

ReadyToRun is off by default, based on the measurements in section 17. Native AOT is not used, and this app's AOT compatibility has not been checked.

Build and tag:

```bash
docker build -t darels-project:local .
docker build --build-arg READY_TO_RUN=true -t darels-project:local-r2r .
```

Confirm the VM CPU architecture and let Docker publish for it. Do not copy an image built for a different architecture. `.dockerignore` keeps `.data`, `docs`, `tests`, databases, `.env*`, `imports`, `*_records.json` and `appsettings.Development.json` out of the image; do not weaken it, because secrets and production exports must never enter an image layer.

Patch cadence: rebuild the image monthly with `--pull` (`docker build --pull`) so the base image and the distribution FFmpeg package are refreshed. Then deploy it with the upgrade steps in section 12.

## 3. Environment variables

ASP.NET Core maps environment variables to configuration keys with `__` in place of `:`. Array items use numeric suffixes, for example `Auth__SuperAdminSubjects__0`.

### 3.1 Core

| Variable | Default | Purpose |
| --- | --- | --- |
| `ASPNETCORE_HTTP_PORTS` | `8080` (image) | Port the app listens on inside the container |
| `ASPNETCORE_ENVIRONMENT` | `Production` | Keep `Production` in deployment; `Development` disables the production error handler and HSTS |
| `AllowedHosts` | `*` | Optional host filtering; set the real hostname if desired |
| `PublicOrigin` | None. Required in Production: startup fails when it is empty. You set it | External HTTPS origin used for canonical URLs, Open Graph, OIDC redirects and similar absolute URLs. Set it explicitly for every environment. A trailing slash is dropped. The app never derives it from the Host header |
| `Database__Path` | `/app/data/dp.db` (image) | SQLite file. Keep on the VM-local volume |
| `DataProtection__KeysPath` | `/app/data/keys` (image) | Persist across restarts and back up with the database |

### 3.2 Storage and processing

| Variable | Default | Purpose |
| --- | --- | --- |
| `Smb__Server` | empty | SMB server address. When set, media lives on the share; when empty, in the local folder `Storage__Root` |
| `Smb__Share` | empty | Share name. Required with `Smb__Server` |
| `Smb__Path` | empty | Folder inside the share that holds the media |
| `Smb__User`, `Smb__Password` | empty | Share credentials. Required with `Smb__Server` |
| `Smb__Domain` | empty | Domain or workgroup, if the server needs one |
| `Storage__Root` | `/app/storage` (image) | Media folder for local mode |
| `Storage__WorkDirectory` | `/app/data/work` (image) | Uploads and encoding scratch space in SMB mode. Keep on the VM disk |
| `Storage__SentinelFile` | empty | A file that must exist in the media folder for storage to count as available |
| `Storage__ThumbnailsDirectory` | `dpThumbnails` | Thumbnail subdirectory |
| `Storage__OriginalsDirectory` | `dp-originals` | Preserved upload originals |
| `Storage__UploadsDirectory` | `dp-uploads` | Upload intake |
| `Storage__StagingDirectory` | `dp-staging` | Job staging before publication |
| `Storage__AssetsDirectory` | `dp-assets` | Validated HLS asset versions |
| `Storage__OutroLandscape` | `dpProcessor/outro/landscape.mp4` | Landscape outro, relative to the media folder |
| `Storage__OutroPortrait` | `dpProcessor/outro/portrait.mp4` | Portrait outro, relative to the media folder |
| `Storage__MinimumFreeBytes` | `2147483648` (2 GiB) | Free-space floor for the share and the working disk |
| `Import__Projects`, `Import__Categories` | empty | PocketBase export files in the media folder, imported at startup while the database has no projects |
| `Processing__FfmpegPath` | `ffmpeg` | FFmpeg executable |
| `Processing__FfprobePath` | `ffprobe` | FFprobe executable |
| `Backup__Directory` | empty | Directory the admin Status page reads to show when the newest file was written. The app does not create backups |

### 3.3 Authentication, analytics and proxy

| Variable | Default | Purpose |
| --- | --- | --- |
| `Auth__Authority` | empty | Rauthy OIDC authority/discovery base |
| `Auth__ClientId` | empty | OIDC client ID |
| `Auth__ClientSecret` | empty | OIDC client secret; supply as a deployment secret, never in the repo or image |
| `Auth__Scopes__0` … | `openid`, `profile`, `email` | Requested scopes, one array item per variable |
| `Auth__RoleClaim` | `roles` | Claim carrying roles |
| `Auth__SuperAdminRole` | empty | Role granting superadmin, if Rauthy supplies one |
| `Auth__AuthorRole` | empty | Role granting author access, if Rauthy supplies one |
| `Auth__SuperAdminSubjects__0` … | empty | Verified `issuer\|subject` identities for superadmins |
| `Auth__AuthorSubjects__0` … | empty | Verified `issuer\|subject` identities for authors |
| `Auth__RequireHttpsMetadata` | `true` | Keep enabled with an HTTPS authority |
| `Auth__SingleSignOut` | `false` | Whether logout also ends the Rauthy session |
| `Analytics__MeasurementId` | empty | Google Analytics ID; also widens the CSP when set |
| `Proxy__KnownProxies__0` … | empty | Trusted proxy IP addresses for forwarded headers |
| `Proxy__KnownNetworks__0` … | empty | Trusted proxy networks. Use the narrowest CIDR that holds the proxy, such as `10.0.0.20/32`. Never a broad Docker range such as `172.16.0.0/12` |

Build arguments (`docker build --build-arg`): `DOTNET_VERSION` (default `11.0`) and `READY_TO_RUN` (default `false`).

For `docker run`, copy `.env.example` to `.env` on the deployment host, fill real values, restrict permissions (`chmod 600 .env`) and pass `--env-file .env`. Values such as `10.0.0.20/32` are placeholders. In Dokploy, set the same names in the application's environment settings.

Encoding settings have one source: the SQLite settings history edited on the admin pages. No environment variable overrides or locks them.

Search matches substrings with `LIKE` and scans the projects table. That is deliberate at this library size (57 projects).

## 4. Running the container

The steps are in [setup.md](setup.md) section 4: a Dokploy application with build type Dockerfile, the environment variables, and one volume at `/app/data`.

Without Dokploy:

```bash
docker build -t darels-project .
docker run -d --name darels-project --restart unless-stopped --env-file .env \
  -p 127.0.0.1:8080:8080 -v dp-data:/app/data --memory 4g --stop-timeout 45 darels-project
```

- The app is plain HTTP inside the network; the proxy terminates TLS.
- Set a memory limit, and a CPU limit if the VM runs other workloads.
- Give the container 45 seconds to stop, above the app's 30-second shutdown timeout.
- The Dokploy volume and resource fields are unverified; confirm them on the real instance.

## 5. Permissions

In the container the app runs as `app` (UID 1654), which owns `/app/data`. On the share it acts as the SMB user, so TrueNAS permissions for that user decide what it can touch.

- Give the SMB user modify permission on the media folder.
- The app creates `dp-assets`, `dp-originals` and `dpThumbnails` as needed. It never changes or deletes legacy media files. Setting a new thumbnail replaces `dpThumbnails/<project>.jpg`.
- Take a dataset snapshot before the first deploy.

## 6. Working disk

An upload needs free space of at least twice its size, both on the share and on the VM disk. During a conversion `/app/data/work` holds a copy of the original and the new streams; both are removed when the job ends. `dp-checkout` leftovers from a crash are cleared at startup.

In SMB mode the app keeps a copy of each thumbnail in `/app/data/work/dp-thumbnail-cache` and serves browsing from it, so home and category pages do not wait for the share. It copies public projects' thumbnails at startup and every hour, copies any other one on first request, and updates the copy when a thumbnail is replaced in the app. A file changed directly on the share appears within an hour. The folder is safe to delete. Playback still reads from the share.

## 7. Sentinel file

`Storage__SentinelFile` is optional. The app already reports storage as unavailable when it cannot sign in or cannot find `Smb__Path`. In local mode, set it to a marker file so an unmounted folder is not mistaken for an empty library. Names must not start with a dot.

## 8. Reverse proxy and forwarded headers

- Dokploy/Traefik terminates TLS and forwards to the container on port 8080. Do not require IIS.
- Set `PublicOrigin` to the exact external HTTPS origin, for example `https://projects.darelisme.my.id`. It must match the origin registered at Rauthy.
- Register the exact OIDC redirect URIs in Rauthy. ASP.NET Core's defaults are `/signin-oidc` for the callback and `/signout-callback-oidc` for the signed-out callback; the app also exposes `/auth/login?returnUrl=` and `POST /auth/logout`. Confirm the actual registered callback path in the built app before changing Rauthy, and do not modify the shared Rauthy instance without authorization.
- Trust forwarded headers only from the proxy. Set `Proxy__KnownProxies__0` to a static proxy address, or set `Proxy__KnownNetworks__0` to the narrowest CIDR that holds the proxy (`/32` for one address). Any container inside a broad range such as `172.16.0.0/12` could otherwise send forwarded headers the app trusts. If the proxy address changes and is not trusted, the app sees the wrong client address. Requests for the `PublicOrigin` host are treated as HTTPS when `PublicOrigin` is HTTPS, so sign-in does not depend on the proxy forwarding the scheme. Blank entries are ignored.
- HSTS is enabled outside Development, so the public origin must be HTTPS. Use `ASPNETCORE_ENVIRONMENT=Development` only for local HTTP testing.
- Large uploads need proxy body-size and timeout settings that do not truncate or time out legitimate media. Verify against the actual Traefik configuration.
- Static SSR does not require WebSocket upgrade support, but keep the proxy's normal HTTP behavior intact.

## 9. Health checks and logs

- `/health/live` reports process liveness.
- `/health/ready` reports readiness, including database and required media storage. A rejected password, unreachable server or missing folder makes readiness fail, and the log and admin Status page say which.
- The storage check writes a temporary file into `dp-uploads`. Readiness and page views reuse the result for 5 seconds. Uploads, thumbnails and publishing run a fresh check before writing.
- Playback errors: the watch page posts to `POST /api/playback-errors` (anonymous). The app logs a warning and stores nothing. It accepts error codes 0 to 4 and a safe project ID, limits the body to 256 bytes, and allows 30 reports per minute for all clients together. Reports appear only in the container log.
- The image's `HEALTHCHECK` runs `dotnet dpOnDotnet.dll healthcheck`, which calls `/health/live` on `127.0.0.1`, using the first port in `ASPNETCORE_HTTP_PORTS` (8080 when unset), with a 5 second timeout and exits 0 or 1. It only asks whether the app is running, so low disk space or an unreachable share does not take the site down. Watch `/health/ready` or the admin Status page for those. An optional URL can be passed: `dotnet dpOnDotnet.dll healthcheck http://127.0.0.1:8080/health/ready`.
- The check runs every 30 seconds with a 10 second timeout, 20 second start period and 3 retries.
- Docker does not restart an unhealthy container by itself. Configure Dokploy or an operator alert if unhealthy containers need action.
- During a share outage, liveness stays up while readiness fails, which is the intended distinction.

## 10. Importing the PocketBase exports

The normal way needs no shell: [setup.md](setup.md) section 5 uses `Import__Projects` and `Import__Categories`.

The command line import remains for local use. It reads export files from disk:

```bash
dotnet dpOnDotnet.dll import --projects p.json --categories c.json --media-root <folder> --dry-run
```

- Back up the database first. SQLite has one writer, so do not import while authors are editing.
- `--media-root` is a local folder used to report missing files; leave it out in SMB mode.
- A re-run skips existing rows. `--update-unedited` replaces only rows still at version 1 with origin `pocketbase`.
- A non-zero exit status means failure.
- If any record is rejected, the whole run is rolled back and nothing is saved.
- A second record with an ID already seen in the same file is skipped and listed in the report. A category reference that does not exist is listed as missing and not linked.
- Options: `--projects` and `--categories` (required), `--media-root`, `--dry-run`, `--report <file>`, `--update-unedited`.

## 11. Backup and restore

### 11.1 What to back up

| Item | Location | Method |
| --- | --- | --- |
| SQLite database | `dp-data` volume, `/app/data/dp.db` | SQLite-consistent backup (below) |
| Data-protection keys | `dp-data` volume, `/app/data/keys` | File copy; required to keep sessions valid after restore |
| Configuration and secrets | Dokploy environment, `.env`, Rauthy client settings | Secure secret store; never commit |
| Media | TrueNAS dataset behind the SMB share | TrueNAS/ZFS snapshots and replication, separately from the database |

The live database uses WAL. Copying only `dp.db` while the app runs is not a valid backup. SQLite checkpoints the WAL automatically once it reaches 1000 pages, its default, so `dp.db-wal` and `dp.db-shm` can hold recent writes at any moment. An offline copy must take all three files. No manual checkpoint is needed.

Data-protection keys in `/app/data/keys` are unencrypted unless `DataProtection__CertificatePath` points to a PKCS#12 certificate (with `DataProtection__CertificatePassword`), mounted read-only as a secret. Anyone with root on the VM or access to the Docker volume can read them, and anyone who holds them can forge session cookies. Restrict access to the `dp-data` volume and to backup copies of it.

`Backup__Directory` is optional. Set it to the directory your backup job writes to if you want the admin Status page to show the newest backup time. The app does not write backups itself.

### 11.2 Offline copy (no extra tools)

```bash
docker stop <container>
docker cp <container>:/app/data ./backup-data-$(date +%F)
docker start <container>
```

This is consistent because no writer is running. The copied directory contains the database, any WAL files and the keys. Keep it off the VM.

### 11.3 Consistent online backup

Use this while the app is running, when `sqlite3` is available on the VM or in a helper environment that can access the database file:

```bash
sqlite3 /path/to/dp.db ".backup '/path/to/backup/dp.db'"
sqlite3 /path/to/backup/dp.db "PRAGMA integrity_check;"
```

`VACUUM INTO` is an equivalent consistent copy:

```bash
sqlite3 /path/to/dp.db "VACUUM INTO '/path/to/backup/dp.db'"
```

The runtime image does not include the `sqlite3` CLI. Run these from the VM host with sqlite3 installed (access to the Docker volume path may require root), or from a pinned helper container you already trust. Do not install tools into the production image just for this. Copy `/app/data/keys` alongside the database backup.

### 11.4 Restore

1. Stop the app.
2. Preserve the current `dp-data` contents (rename or copy them aside); do not delete them.
3. Restore the database file, and remove any stale `dp.db-wal`/`dp.db-shm` that do not belong to the restored database.
4. Restore the data-protection keys to the same configured path.
5. Fix ownership to the container's runtime UID/GID using the image itself:
   ```bash
   docker run --rm --user root --entrypoint chown -v dp-data:/data darels-project:local \
     -R <APP_UID>:<APP_GID> /data
   ```
6. Start the app, confirm `/health/ready`, then check a few projects, a category and a watch page, and sign in.
7. Verify that referenced media exists on the share. The database backup does not contain media.

Rehearse a restore on a copy before relying on it. Retention and the backup destination are operator decisions; keep at least one copy outside the VM and the TrueNAS pool.

## 12. Upgrade

1. Read the release notes and take a database backup plus a keys copy.
2. Record the current image digest and deployment configuration.
3. Build or pull the new image; keep the previous image locally.
4. Redeploy (Dokploy's deploy action, or `docker build` followed by removing and re-running the container).
5. Database migrations run at application startup. The app refuses to start on a database whose schema version is newer than it supports.
6. Check `docker logs -f <container>` and `curl -fsS http://127.0.0.1:8080/health/ready`.
7. Smoke test home, categories, a watch page, sign-in, manage and admin pages, and job status.
8. Keep the previous image and backup until the new version is accepted.

Do not run an upgrade during an active conversion if job state compatibility is uncertain; let jobs finish or stop them according to the job lifecycle documentation.

## 13. Rollback

1. Point Dokploy routing back to the previous deployment, or start the previous image digest.
2. If the new version ran a database migration, the previous image will refuse to start on it, because the app refuses a database newer than it supports. Decide before rolling back: restore the pre-upgrade database backup, which loses writes made after that backup, or reconcile those writes as described below.
3. The data-protection keys are unchanged unless the upgrade changed them; keep the pre-upgrade copy.
4. Media written by the new version remains on the share. The old version may ignore it; do not delete it.
5. After rollback, verify `/health/ready`, sign-in and playback.
6. If the rollback is from the new system to the legacy PocketBase system, remember that PocketBase cannot see writes made in the new SQLite database. Plan reconciliation before switching back.

### 13.1 Reconciling writes made after the backup

The repository has no script for these steps.

1. Stop the app.
2. Copy the current database to a safe place, with its `-wal` and `-shm` files if present. Do not delete it.
3. In that copy, find the writes made after the pre-upgrade backup. Projects, categories and jobs carry `updated_at`, so compare it with the backup time. Settings versions and the audit log are append-only, so new rows are easy to spot.
4. Restore the pre-upgrade backup (section 11.4).
5. Re-apply the changes from step 3 by hand, or accept losing them. Record the decision.
6. Start the restored version. Check `/health/ready`, sign-in and playback.

## 14. Cutover with write freeze

1. Confirm prerequisites: tested image, verified SMB sign-in, configured Rauthy client, fresh backups, exports available, an agreed downtime window and an authorized operator.
2. Back up the old system: PocketBase data directory, exports, uploaded media and configuration.
3. Freeze writes on the old system (maintenance mode or stop it) and record the exact time.
4. Produce final exports after the freeze, and take a final TrueNAS snapshot of the media dataset.
5. Create a fresh SQLite database, run the import dry run, review reconciliation (counts, unresolved files, relationship problems), then run the real import. Resolve blockers before switching.
6. Deploy the new stack in a staging context with the real origin, keys, proxy, volumes and permissions. Test read, watch, sign-in, authoring, upload, SEO output and health.
7. Switch Dokploy routing to the new application only after acceptance and explicit authorization.
8. Smoke test production: home, categories, watch, legacy URLs, sitemap/robots, sign-in, manage, admin, health.
9. Keep the old system, exports and backups untouched during the rollback window. Do not delete them automatically.
10. After the owner accepts the cutover, retire the old system in a separate explicit step.

The write freeze is the point where data reconciliation becomes expensive. Any write after the export but before the switch is lost unless it is re-exported or manually reconciled. Any write in the new database after the switch is invisible to the old system if you roll back.

## 15. When the share fails

Measured against a Samba server in Docker:

| Situation | Behaviour |
| --- | --- |
| Server stopped | Media, watch pages and readiness return 503 right away. `/health/live` and the home page still work |
| Server hung | Requests return 503 after up to 60 seconds. The rest of the app keeps responding |
| Server restarted | The app reconnects on the next request |
| Outage during an encode | The job fails with the reason. Retry it when the share is back |
| Outage at app start | The app starts and reports not ready. A pending first-start import runs on the next restart |

No transaction spans SQLite and the share. A crash between publishing files and updating the database is repaired by the job reconciliation at startup. Behaviour on the real TrueNAS is unverified.

## 16. Troubleshooting

| Symptom | Likely cause | Check and fix |
| --- | --- | --- |
| Container is `unhealthy` | Readiness failing: database or share | Read the log or the admin Status page |
| `rejected the sign-in (STATUS_LOGON_FAILURE)` | Wrong `Smb__User` or `Smb__Password` | Fix the value and redeploy |
| `Cannot open the media share` | Wrong `Smb__Share`, or the user may not use it | Check the share name and its permissions |
| `Cannot connect to the media server` | Wrong address, or port 445 blocked from the VM | Use the IP address; check the firewall |
| `The media folder was not found` | Wrong `Smb__Path` | Match the folder names and capitals |
| `Media uploads directory is not writable` | The user lacks modify permission | Fix the permission on TrueNAS |
| Disk full | Share or VM disk | Free space; do not delete originals |
| SQLite `database is locked` | A command line import while the app runs | Stop concurrent writers |
| Processing job stuck, or stopped after a restart | Interrupted job or share outage | Cancel or retry it on `/admin/jobs` |
| Login redirect loop or callback error | `PublicOrigin`, proxy headers or Rauthy redirect URI mismatch | Set the exact HTTPS origin, narrow trusted proxies, compare registered redirect URIs |
| 502 from the proxy | App not listening, wrong port, or wrong network | Check container logs and `docker port`; confirm the proxy can reach `:8080` |
| Upload fails at large sizes | Proxy body limit or timeout | Raise the Traefik limit and timeout deliberately; check disk space |
| Processing jobs fail immediately | FFmpeg missing or wrong path | `docker exec <c> ffmpeg -version`, check `Processing__FfmpegPath` |
| Watch page returns 404 | Project hidden/archived, hidden category, upload status not `done`, or missing media | Check visibility and upload status in the database and file existence; distinguish missing media from a service outage |
| Uploaded project does not appear publicly | Upload has not finished; public pages show a project only when its upload status is `done` | Check the job on `/admin/jobs` |
| App exits at startup: "database is at version N, which is newer than this app supports" | Image older than the database, for example after a rollback | Run the matching image, or restore the pre-upgrade backup (section 13) |

## 17. Benchmark

`scripts/benchmark.sh` builds the image twice (`READY_TO_RUN=true` and `false`), starts each variant, and measures image size, build time, startup-to-ready latency, idle memory and load results for `/`, `/categories` and optionally `/watch?v=$VIDEO_ID`. It removes only the containers, volumes and images it created.

```bash
VIDEO_ID=<project-id> DATA_DIR=<path-to-a-copy-of-appdata> ./scripts/benchmark.sh
```

Optional environment: `CONCURRENCY`, `REQUESTS`, `WARMUP`, `IDLE_SECONDS`, `READY_TIMEOUT`, `REQUEST_TIMEOUT`, `IMAGE_REPO`, `PORT`, `MEDIA_DIR`. The watch path needs a database that actually contains the project, so point `DATA_DIR` at a copy, never at production data. Run it on the deployment VM for meaningful numbers; laptop results only describe the laptop. 
Results from 2026-12-22 on a development machine (Docker with 1 CPU, 2.3 GiB, arm64), two runs, no watch path:

| Variant | Startup to ready | Idle memory | `/` p95 | `/categories` p95 | Image size |
| --- | --- | --- | --- | --- | --- |
| JIT | 1.51 to 1.58 s | 54 to 59 MiB | 20 to 29 ms | 20 to 21 ms | 1015 MiB |
| ReadyToRun | 1.47 to 1.49 s | 54 to 89 MiB | 32 to 33 ms | 28 to 32 ms | 1019 MiB |

ReadyToRun gave no meaningful startup gain and had slower p95 in both runs, so it is off. Repeat on the x86 VM before relying on this; loaded memory, segment serving and conversion load were not measured.

Run with a published video and local data (10-CPU arm64 Mac, 8 concurrent, 200 requests per path, 2026-12-22):

| Variant | Image size | Build time | Startup to ready | Idle memory | Path | p50 | p95 | Throughput | Error rate |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| jit | 1015 MiB | 12.9 s | 1.49 s | 72.2 MiB | `/` | 17 ms | 28 ms | 296 req/s | 0.0% |
| jit | 1015 MiB | 12.9 s | 1.49 s | 72.2 MiB | `/categories` | 5 ms | 10 ms | 559 req/s | 0.0% |
| jit | 1015 MiB | 12.9 s | 1.49 s | 72.2 MiB | `/watch` | 35 ms | 44 ms | 184 req/s | 0.0% |
| r2r | 1021 MiB | 27.3 s | 1.28 s | 73.5 MiB | `/` | 16 ms | 24 ms | 319 req/s | 0.0% |
| r2r | 1021 MiB | 27.3 s | 1.28 s | 73.5 MiB | `/categories` | 5 ms | 8 ms | 573 req/s | 0.0% |
| r2r | 1021 MiB | 27.3 s | 1.28 s | 73.5 MiB | `/watch` | 33 ms | 42 ms | 199 req/s | 0.0% |

Build times used a warm layer cache.
