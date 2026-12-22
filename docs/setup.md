# Setup: what you need to provide

Everything is set in two web pages, TrueNAS and Dokploy. No shell commands, no Compose file, and no media volume: the app signs in to your SMB share by itself.

Details and troubleshooting are in [deployment.md](deployment.md) and [auth.md](auth.md).

## 1. Before you start

- Dokploy on the VM.
- The TrueNAS SMB share that holds the existing media.
- A Rauthy client (step 3).
- A public HTTPS address served by your reverse proxy.
- Free space on the VM: about 10 GB for the image, plus at least twice your largest video.

## 2. TrueNAS: give the app its own user

Menu names differ a little between TrueNAS versions.

1. Take a snapshot of the dataset that holds the media.
2. Create a user for the app, for example `dpapp`, with SMB access and a long password. It needs no shell.
3. Give that user modify permission on the media folder.
4. Check that the SMB share lets the user in.

No other application needs this password. Other users of the share keep their own access.

## 3. Create the Rauthy client

| Setting | Value |
| --- | --- |
| Redirect URI | `<PublicOrigin>/signin-oidc` |
| Post-logout redirect URI | `<PublicOrigin>/signout-callback-oidc` |
| Flow | Authorization code, PKCE `S256` |
| Scopes | `openid`, `profile`, `email` |

## 4. Dokploy: create the application

1. Create an Application from this repository with the build type set to **Dockerfile**.
2. Add the environment variables below. Write values without quotes, including values with spaces.
3. Add one volume mount at `/app/data`, for example a volume named `dp-data`. It holds the database and sign-in keys. Without it, a redeploy erases them.
4. Point your domain at container port `8080`.
5. Deploy.

The exact Dokploy field names haven't been checked against your instance.

### Media share

| Variable | Required | What to put |
| --- | --- | --- |
| `Smb__Server` | Yes | The TrueNAS IP address. A `.local` name won't resolve inside the container |
| `Smb__Share` | Yes | The share name, such as `files2` |
| `Smb__Path` | If the media is in a folder | The folder inside the share, such as `Server Storage/Backend` |
| `Smb__User` | Yes | `dpapp` |
| `Smb__Password` | Yes | That user's password |
| `Smb__Domain` | Rarely | Only if the server needs a domain or workgroup |

The app connects on port 445.

### Site and sign-in

| Variable | Required | What to put | How to get it |
| --- | --- | --- | --- |
| `PublicOrigin` | Yes. The app won't start without it | `https://projects.example.com`, no path | The address visitors use |
| `Auth__Authority` | For sign-in | Rauthy issuer URL | `issuer` in `<rauthy>/auth/v1/.well-known/openid-configuration`, copied exactly |
| `Auth__ClientId` | For sign-in | Client ID | Rauthy admin UI |
| `Auth__ClientSecret` | Confidential client only | Client secret | Rauthy admin UI |
| `Auth__SuperAdminSubjects__0` | For admin access | `<issuer>\|<user id>` | Issuer as above, then the user's ID (`sub`) in Rauthy |
| `Proxy__KnownNetworks__0` | Behind a proxy | The proxy's address as `/32`, such as `10.0.0.20/32` | The IP your proxy connects from |

Without `Auth__Authority` and `Auth__ClientId` the public site works, and `/manage` and `/admin` answer "Sign-in is not configured".

### Optional

| Variable | Effect |
| --- | --- |
| `Analytics__MeasurementId` | Turns on Google Analytics |
| `Auth__SingleSignOut` | `true` also ends the Rauthy session on sign-out |
| `Auth__AuthorSubjects__0` | Lets another `<issuer>\|<user id>` upload and edit without admin access |
| `Auth__SuperAdminRole`, `Auth__AuthorRole` | Grant access by Rauthy role instead of user ID |
| `Storage__MinimumFreeBytes` | Free-space floor for the share and the VM disk, default 2 GiB |

The full list is in [deployment.md](deployment.md) section 3.

## 5. Bring in the old records (once)

1. In Finder, copy the two PocketBase exports into the media folder. Name them `projects.json` and `categories.json`.
2. In Dokploy, add `Import__Projects=projects.json` and `Import__Categories=categories.json`.
3. Deploy. The log should say `First start import committed: True`.
4. Delete the two files from the share and remove both variables.

The import runs only while the database has no projects. If any record is rejected, nothing is saved and the log names the record.

## 6. Check it works

1. Dokploy shows the container as healthy. If it doesn't, the log says why, for example a rejected password or a missing folder.
2. The public address shows your projects, and one old video plays.
3. You can sign in and open `/admin`.
4. Upload a short clip, publish it, and open it signed out.

## Keep these safe

- The environment values, above all the two passwords.
- The `/app/data` volume. Back it up as described in [deployment.md](deployment.md) section 11.
