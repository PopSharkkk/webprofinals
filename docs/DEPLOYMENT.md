# Deployment (MonsterASP.NET)

TeamUp targets the MonsterASP.NET free plan (.NET 10 on IIS, 5 GB disk, 256 MB RAM, `*.runasp.net` subdomain, no credit card required).

## Build and publish

Run from the repository root:

```bash
npm ci
npm run build:css
dotnet publish src/TeamUp.Web/TeamUp.Web.csproj -c Release -o publish
```

The `publish/` folder contains the compiled app, `wwwroot/css/app.css`, and `web.config` for IIS.

## Upload and persistent storage

1. Upload the contents of `publish/` to the site's `wwwroot/` directory via MonsterASP File Manager or FTP.
2. On first startup, `DbSeeder.EnsureInitializedAsync` creates and migrates `data/teamup.db` and writes Data Protection keys to `data/keys/`.
3. When redeploying later, do not overwrite `data/teamup.db` or `data/keys/` so existing accounts, squads, and login cookies stay intact.
4. Set `DB_PATH` in `web.config` (or environment variables) if you move the SQLite file outside `data/teamup.db`.

## HTTPS setup

Authentication cookies use `CookieSecurePolicy.SameAsRequest` with forwarded headers enabled (`X-Forwarded-For`, `X-Forwarded-Proto`), so login works over HTTP right after upload. Once the site is live on your `*.runasp.net` domain, request the free Let's Encrypt SSL certificate from the MonsterASP control panel (requires a support ticket review).

## Automated deployment (GitHub Actions)

Pushes to `main` (and manual **Actions → deploy → Run workflow** triggers) automatically build and deploy to MonsterASP.NET via [`.github/workflows/deploy.yml`](../.github/workflows/deploy.yml).

Add these **Repository secrets** in GitHub (**Settings → Secrets and variables → Actions**):

- `MONSTERASP_SFTP_HOST`: SFTP server hostname from MonsterASP **Overview → FTP / SFTP access** (e.g. `site118851.siteasp.net`)
- `MONSTERASP_SFTP_USER`: SFTP login username (e.g. `site118851`)
- `MONSTERASP_SFTP_PASSWORD`: SFTP password from MonsterASP

Optional **Repository variable**:

- `DEPLOY_URL`: Smoke-check URL (defaults to `http://teamup.flyasp.net`; update to `https://teamup.flyasp.net` once SSL is active).

The workflow uploads `app_offline.htm` so IIS releases DLL locks, mirrors `publish/` to `/wwwroot` while excluding `data/` and `logs/`, removes `app_offline.htm`, and runs `scripts/smoke.sh`.

## Smoke check

After uploading, verify the health endpoint and home page:

```bash
scripts/smoke.sh http://teamup.flyasp.net
```
