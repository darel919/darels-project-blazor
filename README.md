# dpOnDotnet

dpOnDotnet is the ASP.NET Core (Razor, static server rendering) version of the darelsProject video library. It serves a public catalogue of videos, a watch page with HLS playback, categories and search, and an authoring area for uploads, encoding, and management. Data is stored in SQLite. Media is stored as files on disk. Sign-in uses an existing Rauthy OIDC provider.

The app replaces the earlier Blazor app, the Next.js front end, and the Elysia and PocketBase backend. HLSConverter's processing steps now run inside the app through FFmpeg. [docs/migration-matrix.md](docs/migration-matrix.md) lists every migrated behaviour, its new location, and how it was verified.

**Deploying?** Start with [docs/setup.md](docs/setup.md): the environment variables, Rauthy client, SMB share and first run.

## Requirements

- .NET 11 SDK (the project targets `net11.0`; `global.json` does not pin a version)
- FFmpeg and FFprobe on `PATH`, or set `Processing:FfmpegPath` and `Processing:FfprobePath`
- Docker, for the test command and for deployment

## Local run

1. Create the media root. The app starts without it, but storage stays not ready and media endpoints return 503 until it exists:

   ```sh
   mkdir -p .data/media
   ```

2. Start the app from the project directory. The `http` profile listens on `http://localhost:5124` with the `Development` environment:

   ```sh
   dotnet run --launch-profile http
   ```

3. Open `http://localhost:5124`.

Without sign-in configuration, public pages work. Protected pages (`/manage`, `/admin`) and protected API routes (`/api/uploads`, `/api/jobs`, `/api/projects/{id}/thumbnail`) return 503 with the text "Sign-in is not configured". Set the `Auth` keys below to enable them.

The app creates `.data/dp.db` and `.data/keys` on first run. Both are under `.data/`, which is ignored by Git and by the Docker build context.

## Tests

Run the xUnit tests in the SDK 11.0 container, from the repository root:

```sh
docker run --rm -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:11.0 dotnet test tests/dpOnDotnet.Tests/dpOnDotnet.Tests.csproj
```

The test runner is Microsoft.Testing.Platform, set in `global.json`. The build writes `bin/` and `obj/` into the repository, which Git ignores.

The encode tests need FFmpeg in the container and skip without it. Current results are in [docs/completion-report.md](docs/completion-report.md).

## Configuration

Configuration comes from `appsettings.json`, `appsettings.{Environment}.json`, environment variables, and command-line arguments. In environment variables, use `__` in place of `:`, for example `Auth__Authority`.

These keys are defined in the code:

| Key | Default | Purpose |
| --- | --- | --- |
| `PublicOrigin` | None in `appsettings.json`. Required in `Production`: startup fails if it is empty. Other environments use `http://localhost:8080`; `appsettings.Development.json` sets `http://localhost:5124` | Public origin used for canonical URLs, the sitemap, and the sign-in callback. Must be a plain `http` or `https` origin with no path, query, or user info. A trailing slash is accepted and dropped. |
| `Database:Path` | `.data/dp.db` | SQLite file. Resolved from the working directory. |
| `Smb:Server` | empty | Set it, with `Smb:Share`, `Smb:User` and `Smb:Password`, to keep media on an SMB share instead of `Storage:Root`. |
| `Storage:Root` | `.data/media` | Media root. When it is missing, the app still starts, storage reports not ready, and media endpoints return 503. Resolved from the content root. |
| `Storage:SentinelFile` | empty | Relative path of a file that must exist under the media root for storage to count as available. Empty disables the check. Use it to detect an unmounted share. |
| `Storage:MinimumFreeBytes` | 2 GiB | Storage is reported as not ready when free space falls below this value. |
| `Processing:FfmpegPath` | `ffmpeg` | FFmpeg executable. |
| `Processing:FfprobePath` | `ffprobe` | FFprobe executable. |
| `DataProtection:KeysPath` | `.data/keys` | Directory for data-protection keys. Resolved from the content root. Keys are stored unencrypted; see [docs/deployment.md](docs/deployment.md) section 11.1. |
| `Backup:Directory` | empty | Directory the admin Status page reads to show when the newest file was written. The app does not create backups. |
| `Auth:Authority` | empty | Rauthy issuer URL. Sign-in is off while this is empty. |
| `Auth:ClientId` | empty | Rauthy client ID. Sign-in is off while this is empty. |
| `Auth:ClientSecret` | empty | Rauthy client secret. |
| `Auth:SuperAdminSubjects` | empty | Entries as `issuer\|subject`. |
| `Auth:AuthorSubjects` | empty | Entries as `issuer\|subject`. |
| `Analytics:MeasurementId` | empty | Google Analytics measurement ID. When set, the Content-Security-Policy allows the Google Analytics hosts. |
| `Proxy:KnownProxies` | empty | Reverse proxy addresses whose forwarded headers are trusted. |
| `Proxy:KnownNetworks` | empty | Reverse proxy networks whose forwarded headers are trusted. |

The `Auth` section also takes `Scopes` (default `openid profile email`), `RoleClaim` (default `roles`), `SuperAdminRole`, `AuthorRole`, `RequireHttpsMetadata` (default `true`), and `SingleSignOut` (default `false`). [docs/auth.md](docs/auth.md) explains how these combine.

## Commands

- `dotnet dpOnDotnet.dll healthcheck [url]` checks `http://127.0.0.1:8080/health/ready` by default. The Dockerfile uses it for the container health check.
- `dotnet dpOnDotnet.dll import --projects <json> --categories <json> [--media-root <dir>] [--dry-run] [--report <file>] [--update-unedited]` imports a PocketBase export. The import runs in one transaction. A dry run rolls back, and a single rejected record rolls back the whole import. A re-run skips existing rows. `--update-unedited` replaces only rows that are still at version 1 and still have origin `pocketbase`.

## Health endpoints

- `/health/live` reports that the process is running.
- `/health/ready` returns 503 when the database or the media root is not ready.

## Documentation

- [docs/auth.md](docs/auth.md): sign-in, access rules, and Rauthy configuration.
- [docs/deployment.md](docs/deployment.md): Docker image, environment variables, running the container, and the TrueNAS SMB setup.
- [docs/migration-matrix.md](docs/migration-matrix.md): what moved from the old system, where it lives now, and how it was verified.
