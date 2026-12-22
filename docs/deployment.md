# Deployment

Target: Dokploy running in a VM hosted on TrueNAS, with the application in a single Docker container. Existing media stays on TrueNAS and reaches the container through a Docker-managed NFS volume. SQLite and ASP.NET data-protection keys stay on persistent storage local to the VM.

Files this document describes: `Dockerfile`, `.dockerignore`, `compose.yaml`, `compose.nfs.yaml`, `.env.example`, `appsettings.json`, `scripts/benchmark.sh`.

## Verification status

The image build and the container flow were run locally on a development Mac. Nothing was run on TrueNAS, Dokploy, Rauthy or the deployment VM.

| Item | Status |
| --- | --- |
| Image contents, configuration keys, compose files | Checked against the repository files listed above |
| `docker build`, container start, health endpoints | Passed locally with a test OIDC provider |
| TrueNAS export, NFS mount into Docker, UID/GID and ACLs | Unverified until run on the real TrueNAS and VM. The NFS mount options have not been tested against the real TrueNAS |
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

VM-local Docker volume appdata -> /app/data
  dp.db (SQLite, WAL), keys/ (ASP.NET data protection)

TrueNAS NFS export -> Docker NFS volume media-nfs -> /app/storage
  legacy HLS files, thumbnails, dp-assets, dp-originals, dp-uploads, dp-staging
```

The SQLite database must not live on the NFS media volume. SQLite locking on network filesystems is unsafe, and a media outage would otherwise take down all metadata. Keep the database and keys on the VM-local `appdata` volume, and keep media on NFS.

SQLite runs in WAL mode. Connections wait up to 15 seconds for a lock (`busy_timeout`). Write transactions take the write lock at the start (`BEGIN IMMEDIATE`), so a second writer waits up to the busy timeout.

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

Patch cadence: rebuild the image monthly with `--pull` (`docker compose build --pull`, or `docker build --pull`) so the base image and the distribution FFmpeg package are refreshed. Then deploy it with the upgrade steps in section 12.

## 3. Environment variables

ASP.NET Core maps environment variables to configuration keys with `__` in place of `:`. Array items use numeric suffixes, for example `Auth__SuperAdminSubjects__0`.

### 3.1 Core

| Variable | Default | Purpose |
| --- | --- | --- |
| `ASPNETCORE_HTTP_PORTS` | `8080` (image) | Port the app listens on inside the container |
| `ASPNETCORE_ENVIRONMENT` | `Production` | Keep `Production` in deployment; `Development` disables the production error handler and HSTS |
| `AllowedHosts` | `*` | Optional host filtering; set the real hostname if desired |
| `PublicOrigin` | None. Required in Production: startup fails when it is empty. Compose sets it (see 3.4) | External HTTPS origin used for canonical URLs, Open Graph, OIDC redirects and similar absolute URLs. Set it explicitly for every environment. A trailing slash is dropped. The app never derives it from the Host header |
| `Database__Path` | `/app/data/dp.db` (image) | SQLite file. Keep on the VM-local volume |
| `DataProtection__KeysPath` | `/app/data/keys` (image) | Persist across restarts and back up with the database |

### 3.2 Storage and processing

| Variable | Default | Purpose |
| --- | --- | --- |
| `Storage__Root` | `/app/storage` (image) | Media root; the NFS volume mount point |
| `Storage__SentinelFile` | empty | Set to `dp-media-root` for NFS deployments (see section 7). Names must not start with a dot |
| `Storage__ThumbnailsDirectory` | `dpThumbnails` | Thumbnail subdirectory |
| `Storage__OriginalsDirectory` | `dp-originals` | Preserved upload originals |
| `Storage__UploadsDirectory` | `dp-uploads` | Upload intake |
| `Storage__StagingDirectory` | `dp-staging` | Job staging before publication |
| `Storage__AssetsDirectory` | `dp-assets` | Validated HLS asset versions |
| `Storage__OutroLandscape` | `dpProcessor/outro/landscape.mp4` | Landscape outro, relative to the media root |
| `Storage__OutroPortrait` | `dpProcessor/outro/portrait.mp4` | Portrait outro, relative to the media root |
| `Storage__MinimumFreeBytes` | `2147483648` (2 GiB) | Free-space floor used for storage health and write admission |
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
| `Proxy__KnownNetworks__0` … | empty; `compose.nfs.yaml` sets it from `PROXY_NETWORK`, which has no default | Trusted proxy networks. Use the narrowest CIDR that holds the proxy, such as `10.0.0.20/32`. Never a broad Docker range such as `172.16.0.0/12` |

### 3.4 Compose variables

These are read by the compose files, not by the application.

| Variable | Used by | Purpose |
| --- | --- | --- |
| `APP_PORT` | `compose.yaml` | Host port for `8080`, bound to `127.0.0.1` only |
| `APP_MEMORY_LIMIT` | `compose.yaml` | Container memory limit (`mem_limit`). Default `4g` |
| `APP_CPUS` | `compose.yaml` | Container CPU limit (`cpus`). Default `0` (no limit) |
| `PUBLIC_ORIGIN` | both | Maps to `PublicOrigin`. Required: Compose refuses to start without it |
| `OIDC_AUTHORITY` | both | Maps to `Auth__Authority` |
| `OIDC_CLIENT_ID` | both | Maps to `Auth__ClientId` |
| `OIDC_CLIENT_SECRET` | both | Maps to `Auth__ClientSecret` |
| `SUPERADMIN_SUBJECT` | both | Maps to `Auth__SuperAdminSubjects__0` |
| `NFS_SERVER` | `compose.nfs.yaml` | TrueNAS address as seen from the VM |
| `NFS_EXPORT` | `compose.nfs.yaml` | Exact NFS export path, including spaces if present |
| `APP_UID`, `APP_GID` | `compose.nfs.yaml` | Container identity; must be able to read existing media and write the intended upload, staging, asset, original and thumbnail directories. Required, no default in the compose file. `.env.example` uses `1654`, the image's `app` user |
| `STORAGE_SENTINEL` | `compose.nfs.yaml` | Maps to `Storage__SentinelFile`. Defaults to `dp-media-root` |
| `PROXY_NETWORK` | `compose.nfs.yaml` | Maps to `Proxy__KnownNetworks__0`. Required, no default. Set it to the reverse proxy's address with `/32`, for example `10.0.0.20/32`. Do not use `172.16.0.0/12`, which trusts every container on the Docker bridge range to set forwarded headers |

Build arguments (`docker build --build-arg`): `DOTNET_VERSION` (default `11.0`) and `READY_TO_RUN` (default `false`).

Copy `.env.example` to `.env` on the deployment host, fill real values, and restrict permissions (`chmod 600 .env`). Values in `.env.example` such as `10.0.0.10` and `/mnt/pool/dataset/Backend` are placeholders, not the owner's real paths.

Encoding settings have one source: the SQLite settings history edited on the admin pages. No environment variable overrides or locks them.

Search matches substrings with `LIKE` and scans the projects table. That is deliberate at this library size (57 projects).

## 4. Compose deployment

Local or fixture-backed run:

```bash
PUBLIC_ORIGIN=http://localhost:8080 docker compose up -d --build
```

Production with the NFS media volume:

```bash
docker compose -f compose.yaml -f compose.nfs.yaml config
docker compose -f compose.yaml -f compose.nfs.yaml up -d --build
docker compose -f compose.yaml -f compose.nfs.yaml logs -f app
```

`compose.yaml` publishes `127.0.0.1:${APP_PORT:-8080}:8080`, so the port is reachable only from the VM itself. The proxy must reach the container by a route that works with this loopback-only binding. Confirm that on the real Dokploy instance; it is unverified. The app is plain HTTP inside the network; the proxy terminates TLS.

`compose.yaml` caps the container with `mem_limit: ${APP_MEMORY_LIMIT:-4g}` and `cpus: ${APP_CPUS:-0}`. Passing `compose.nfs.yaml` with it keeps these limits. Set them for the VM. `stop_grace_period` is 45 seconds, above the app's 30-second shutdown timeout.

`compose.nfs.yaml` overrides the app user with `APP_UID:APP_GID`, sets the sentinel file and proxy network, and replaces the local `media` volume with the NFS-backed `media-nfs` volume using `nocopy: true`.

In Dokploy, prefer a Compose-type application for the NFS-backed deployment: the single-application mount UI may not expose Docker volume `driver_opts`. Set the environment values in Dokploy's environment settings rather than committing a `.env` file. The exact Dokploy fields are unverified; confirm them on the real instance.

## 5. UID/GID, ownership and ACLs

The image runs as `app`. In the current base image its UID/GID is `1654`, which is the default in `.env.example` and the owner of `/app/data` and `/app/storage`. Confirm it on the built image:

```bash
docker run --rm --entrypoint id darels-project:local app
```

`compose.nfs.yaml` requires `APP_UID` and `APP_GID` and runs the container as that identity. Two workable strategies:

1. Keep the image's `app` user and grant that UID/GID access to the NFS share with an ACL or matching ownership.
2. Set `APP_UID`/`APP_GID` to the identity that owns the existing TrueNAS files.

With strategy 2, the `appdata` volume is still owned by the image's `app` user from initialization. Fix it once if SQLite cannot write:

```bash
docker run --rm --user root --entrypoint chown -v <compose-project>_appdata:/data darels-project:local \
  -R <APP_UID>:<APP_GID> /data
```

Notes:

- Do not run `chmod -R` or `chown -R` over the existing media library. Change access only on the specific directories that need writes, and only after a snapshot.
- Every parent directory needs execute (`x`) permission for the container UID, or the mount will look empty or inaccessible.
- TrueNAS may use NFSv4 ACLs or POSIX ACLs depending on dataset settings. A placeholder POSIX example is `setfacl -m u:<APP_UID>:r-x '<dir>'` for read access and `rwx` for writable subdirectories. Verify the exact syntax and semantics against the actual TrueNAS version and dataset ACL type before applying.
- Check export mapping: root squash is irrelevant for a non-root container, but `all_squash` would map the container UID to the anonymous user and can break writes. Inspect the actual export options.
- Restrict NFS to the VM subnet. Never expose NFS to the public internet.
- Intended writable areas are uploads, staging, assets, originals and thumbnails. Legacy media can stay read-only if the app does not need to modify it; the existing files must never be modified or deleted.

All permission steps are unverified until tested against the real share with a non-destructive test file.

## 6. TrueNAS NFS share and Docker-managed volume

Placeholders only. Replace `<TRUENAS_IP>`, `<VM_SUBNET>`, `<POOL>`, `<DATASET>`, `<EXPORT_PATH>` and `<MOUNT_TEST_DIR>` with the real environment. The Mac path `/Volumes/files2/Server Storage/Backend` is a client view; it is not the export path.

1. Identify the dataset and directory that holds the existing library, on the order of `/mnt/<POOL>/<DATASET>/Backend`. Confirm it is the same content the Mac sees.
2. Take a TrueNAS snapshot of the dataset and record its name. This is the safety net for every later permission or mount test.
3. Create or verify an NFS share for that directory: NFSv4 (the compose example uses 4.1), restricted to `<VM_SUBNET>`, not public. Note the exact export path, including spaces and case.
4. On the VM, verify the NFS client and reachability, then mount read-only in a scratch directory:
   ```bash
   sudo mount -t nfs -o nfsvers=4.1,ro <TRUENAS_IP>:<EXPORT_PATH> <MOUNT_TEST_DIR>
   ls -la <MOUNT_TEST_DIR>
   sudo umount <MOUNT_TEST_DIR>
   ```
   Compare a few representative files with the Mac view.
5. Create the sentinel file at the media root as an authorized administrator: `touch '<EXPORT_PATH>/dp-media-root'`. If the root is read-only for the app, that is fine; the sentinel only needs to exist.
6. Deploy with `NFS_SERVER`, `NFS_EXPORT`, `APP_UID`, `APP_GID` and `STORAGE_SENTINEL` set. Inspect:
   ```bash
   docker volume inspect <compose-project>_media-nfs
   docker exec -it <container> ls -la /app/storage
   ```
7. Perform a controlled write, rename and remove only in an approved test directory inside `/app/storage`, then delete the test file.
8. Restart the container and confirm the same files remain. Reboot the VM in a safe window and confirm the volume mounts again.
9. Test an NFS outage and recovery in a safe window before trusting the failure behavior in section 15.

Docker volume `driver_opts` are fixed when the volume is created. Changing server, export or mount options requires a new volume name (for example `media-nfs-v2`) and a compose update. Do not delete the existing volume to "recreate" it until the new one is verified. `nocopy: true` prevents Docker from copying image content into the share on first mount.

The `addr=...,nfsvers=4.1,rw,hard,timeo=600,retrans=2,noatime` options in `compose.nfs.yaml` are a starting point, not a verified production choice. They have not been tested against the real TrueNAS. `hard` retries forever and can block I/O during an outage. Evaluate `soft` versus `hard`, timeouts and retransmissions for the real kernel and TrueNAS version, and record the decision.

## 7. Sentinel file

`Storage__SentinelFile` (`dp-media-root` in the NFS compose example) marks a real media root. When set, the app treats storage as available only if the sentinel exists at `Storage__Root`. This prevents an unmounted or empty local directory from being reported as a healthy media library.

- Create it once at the root of the NFS export.
- Keep it when copying or reorganizing the share; it is a marker, not a lock.
- Leave the setting empty only for local development or fixture-backed runs where the sentinel is not wanted.
- Never point the app at an empty fallback directory to make readiness pass. A missing mount must produce a not-ready state and failing media operations.

## 8. Reverse proxy and forwarded headers

- Dokploy/Traefik terminates TLS and forwards to the container on port 8080. Do not require IIS.
- Set `PublicOrigin` to the exact external HTTPS origin, for example `https://projects.darelisme.my.id`. It must match the origin registered at Rauthy.
- Register the exact OIDC redirect URIs in Rauthy. ASP.NET Core's defaults are `/signin-oidc` for the callback and `/signout-callback-oidc` for the signed-out callback; the app also exposes `/auth/login?returnUrl=` and `POST /auth/logout`. Confirm the actual registered callback path in the built app before changing Rauthy, and do not modify the shared Rauthy instance without authorization.
- Trust forwarded headers only from the proxy. Set `Proxy__KnownProxies__0` to a static proxy address, or set `PROXY_NETWORK` for `compose.nfs.yaml` to the narrowest CIDR that holds the proxy (`/32` for one address). `compose.nfs.yaml` has no default network. Any container inside a broad range such as `172.16.0.0/12` could otherwise send forwarded headers the app trusts. If the proxy address changes and is not trusted, the app sees the wrong scheme or host, which typically shows up as redirect loops or an HTTP OIDC redirect.
- HSTS is enabled outside Development, so the public origin must be HTTPS. Use `ASPNETCORE_ENVIRONMENT=Development` only for local HTTP testing.
- Large uploads need proxy body-size and timeout settings that do not truncate or time out legitimate media. Verify against the actual Traefik configuration.
- Static SSR does not require WebSocket upgrade support, but keep the proxy's normal HTTP behavior intact.

## 9. Health checks and logs

- `/health/live` reports process liveness.
- `/health/ready` reports readiness, including database and required media storage. With `Storage__SentinelFile` set, a missing mount must make readiness fail rather than report healthy.
- The storage check writes a temporary file into the uploads directory. The result is cached for 5 seconds, so the file is written at most every 5 seconds.
- Playback errors: the watch page posts to `POST /api/playback-errors` (anonymous). The app logs a warning and stores nothing. It accepts error codes 0 to 4 and a safe project ID, limits the body to 256 bytes, and allows 30 reports per minute for all clients together. Reports appear only in the container log.
- The image's `HEALTHCHECK` runs `dotnet dpOnDotnet.dll healthcheck`, which calls `http://127.0.0.1:8080/health/ready` with a 5 second timeout and exits 0 or 1. An optional URL can be passed: `dotnet dpOnDotnet.dll healthcheck http://127.0.0.1:8080/health/ready`.
- The check runs every 30 seconds with a 10 second timeout, 20 second start period and 3 retries.
- Docker does not restart an unhealthy container by itself. Configure Dokploy or an operator alert if unhealthy containers need action.
- During an NFS outage, liveness may stay up while readiness fails, which is the intended distinction. Kernel-blocked NFS I/O can also make a readiness check hang; see section 15.

## 10. Import CLI

The import runs inside the application process, initializes/migrates the database first, and does not start hosted workers. Use the image that matches the deployment.

```bash
dotnet dpOnDotnet.dll import --projects p.json --categories c.json --media-root /app/storage --dry-run
```

With Compose, the entrypoint is already `dotnet dpOnDotnet.dll`, so arguments are appended:

```bash
docker compose run --rm -v "$PWD/imports:/imports:ro" app \
  import --projects /imports/p.json --categories /imports/c.json --media-root /app/storage --dry-run
```

Then repeat without `--dry-run` after reviewing the report.

Operational rules:

- Back up the database first. Prefer importing into a fresh database before cutover.
- Stop the app or accept that it must not write during the import. SQLite has one writer; a long import racing author edits is not a supported workflow.
- Keep exports and media read-only during import. Mount them read-only.
- `--media-root` is the container's media root (`/app/storage`), not the Mac or TrueNAS client path. File references are resolved against it.
- The dry run must not mutate data. Review source counts, imported/updated/skipped/rejected counts, unresolved relationships and missing files in its report.
- A re-run skips existing rows. `--update-unedited` replaces only rows that are still at version 1 and still have origin `pocketbase`, so author edits are kept.
- A non-zero exit status means failure. Do not assume the database is unchanged; inspect the report and restore the backup if needed.
- Options: `--projects` and `--categories` (required), `--media-root`, `--dry-run`, `--report <file>`, `--update-unedited`. An unknown option fails the command.

## 11. Backup and restore

### 11.1 What to back up

| Item | Location | Method |
| --- | --- | --- |
| SQLite database | `appdata` volume, `/app/data/dp.db` | SQLite-consistent backup (below) |
| Data-protection keys | `appdata` volume, `/app/data/keys` | File copy; required to keep sessions valid after restore |
| Configuration and secrets | Dokploy environment, `.env`, Rauthy client settings | Secure secret store; never commit |
| Media | TrueNAS dataset behind the NFS export | TrueNAS/ZFS snapshots and replication, separately from the database |

The live database uses WAL. Copying only `dp.db` while the app runs is not a valid backup. SQLite checkpoints the WAL automatically once it reaches 1000 pages, its default, so `dp.db-wal` and `dp.db-shm` can hold recent writes at any moment. An offline copy must take all three files. No manual checkpoint is needed.

Data-protection keys in `/app/data/keys` are unencrypted unless `DataProtection__CertificatePath` points to a PKCS#12 certificate (with `DataProtection__CertificatePassword`), mounted read-only as a secret. Anyone with root on the VM or access to the Docker volume can read them, and anyone who holds them can forge session cookies. Restrict access to the `appdata` volume and to backup copies of it.

`Backup__Directory` is optional. Set it to the directory your backup job writes to if you want the admin Status page to show the newest backup time. The app does not write backups itself.

### 11.2 Offline copy (no extra tools)

```bash
docker compose stop app
docker cp <container>:/app/data ./backup-appdata-$(date +%F)
docker compose start app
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
2. Preserve the current `appdata` contents (rename or copy them aside); do not delete them.
3. Restore the database file, and remove any stale `dp.db-wal`/`dp.db-shm` that do not belong to the restored database.
4. Restore the data-protection keys to the same configured path.
5. Fix ownership to the container's runtime UID/GID using the image itself:
   ```bash
   docker run --rm --user root --entrypoint chown -v <compose-project>_appdata:/data darels-project:local \
     -R <APP_UID>:<APP_GID> /data
   ```
6. Start the app, confirm `/health/ready`, then check a few projects, a category and a watch page, and sign in.
7. Verify that referenced media exists on the NFS volume. The database backup does not contain media.

Rehearse a restore on a copy before relying on it. Retention and the backup destination are operator decisions; keep at least one copy outside the VM and the TrueNAS pool.

## 12. Upgrade

1. Read the release notes and take a database backup plus a keys copy.
2. Record the current image digest and deployment configuration.
3. Build or pull the new image; keep the previous image locally.
4. Redeploy (`docker compose up -d --build`, or Dokploy's deploy action).
5. Database migrations run at application startup. The app refuses to start on a database whose schema version is newer than it supports.
6. Check `docker compose logs -f app` and `curl -fsS http://127.0.0.1:8080/health/ready`.
7. Smoke test home, categories, a watch page, sign-in, manage and admin pages, and job status.
8. Keep the previous image and backup until the new version is accepted.

Do not run an upgrade during an active conversion if job state compatibility is uncertain; let jobs finish or stop them according to the job lifecycle documentation.

## 13. Rollback

1. Point Dokploy routing back to the previous deployment, or start the previous image digest.
2. If the new version ran a database migration, the previous image will refuse to start on it, because the app refuses a database newer than it supports. Decide before rolling back: restore the pre-upgrade database backup, which loses writes made after that backup, or reconcile those writes as described below.
3. The data-protection keys are unchanged unless the upgrade changed them; keep the pre-upgrade copy.
4. Media written by the new version remains on NFS. The old version may ignore it; do not delete it.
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

1. Confirm prerequisites: tested image, verified NFS mount, configured Rauthy client, fresh backups, exports available, an agreed downtime window and an authorized operator.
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

## 15. NFS failure behaviour and limits

- At container start, Docker must mount the NFS volume. If the export is unreachable, the container may not start at all and Dokploy reports a deploy failure. A restart policy does not mount the share for you.
- At runtime with `hard` mounts, I/O against a lost server can block in the kernel indefinitely (retrying every `timeo`/`retrans` interval). .NET cancellation and request timeouts do not reliably interrupt kernel-blocked NFS calls.
- Requests that touch media can hang; writes must not silently succeed or fall back to a local directory. Readiness should fail while the sentinel is unreachable. During a kernel block, even the readiness check can hang.
- Processing jobs can remain stuck until NFS returns. Bounded worker counts limit thread growth, but blocked I/O threads are not freed by cancellation.
- SQLite stays local and may keep serving metadata, but playback, thumbnails, uploads and publication depend on the media mount.
- No transactional guarantee exists between SQLite and NFS. A crash between filesystem promotion and database pointer update must be handled by the application's idempotent recovery; do not assume one transaction spans both.
- Atomic rename semantics on NFS must be verified in the actual setup. If they are not reliable, use the immutable-version-plus-database-pointer approach the app is designed for.
- Recovery: fix the server or network, confirm the export is reachable from the VM, check that the sentinel is visible in the container, and restart the container if the mount is stale. Re-test after every TrueNAS or VM reboot.
- `soft` mounts return errors instead of hanging but risk silent partial writes or corruption for media operations. Do not switch to `soft` casually; test and document the decision.
- Docker named volumes backed by NFS are still remote. The volume name does not make data local and does not guarantee any Dokploy backup behavior.

All failure behavior above is unverified until tested in a safe window on the real TrueNAS/Dokploy setup.

## 16. Troubleshooting

| Symptom | Likely cause | Check and fix |
| --- | --- | --- |
| Container is `unhealthy` | Readiness failing: database, sentinel or mount | `docker logs`, `docker exec <c> dotnet dpOnDotnet.dll healthcheck`, check `/app/storage` and `/app/data` |
| `/app/storage` is empty | NFS not mounted, wrong export, or Docker copied an empty dir | `docker volume inspect`; check `mount` output for `nfs`; `showmount -e <TRUENAS_IP>` where available; verify the export path |
| Permission denied writing media | UID/GID mismatch, missing ACL, parent directory without execute, or `all_squash` | Test as the container user in an approved directory; review ACLs and export options |
| SQLite `database is locked` or I/O error | Long import while the app runs, or database on NFS | Stop concurrent writers; confirm `/app/data` is on the VM-local volume |
| Login redirect loop or callback error | `PublicOrigin`, proxy headers or Rauthy redirect URI mismatch | Set the exact HTTPS origin, narrow trusted proxies, compare registered redirect URIs |
| 502 from the proxy | App not listening, wrong port, or wrong network | Check container logs and `docker port`; confirm the proxy can reach `:8080` |
| Upload fails at large sizes | Proxy body limit or timeout | Raise the Traefik limit and timeout deliberately; check disk space |
| Disk full | Media or appdata volume | `df -h`, check `Storage__MinimumFreeBytes`; do not delete originals |
| Processing jobs fail immediately | FFmpeg missing or wrong path | `docker exec <c> ffmpeg -version`, check `Processing__FfmpegPath` |
| Watch page returns 404 | Project hidden/archived, hidden category, upload status not `done`, or missing media | Check visibility and upload status in the database and file existence; distinguish missing media from a service outage |
| Uploaded project does not appear publicly | Upload has not finished; public pages show a project only when its upload status is `done` | Check the job on `/admin/jobs` |
| Processing job stuck, or stopped after a restart | Interrupted job, NFS outage, or a job still in progress | Open `/admin/jobs` (SuperAdmin) and cancel or retry the job. After a restart the app re-queues interrupted jobs up to the attempt limit, then marks them failed |
| App exits at startup: "database is at version N, which is newer than this app supports" | Image older than the database, for example after a rollback | Run the matching image, or restore the pre-upgrade backup (section 13) |
| Stale file handle | NFS server restarted or export changed | Remount by restarting the container; verify the sentinel |
| Deploy fails on the volume | NFS unreachable from the VM | Check VM routing, firewall, export restrictions, and NFS client support |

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
