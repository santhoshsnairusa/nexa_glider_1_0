# Purpose: Pull GHCR application images and start the server Compose stack.
# Requires an environment file; optionally uses GHCR_TOKEN for private images.
# Does not initialize or migrate the database.
param(
    [string]$EnvFile = ".env.server"
)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

if (-not (Test-Path $EnvFile)) {
    throw "Missing $EnvFile. Create it from .env.server.example."
}

Get-Content $EnvFile | ForEach-Object {
    if ($_ -match '^([^#][^=]*)=(.*)$') {
        [Environment]::SetEnvironmentVariable($matches[1].Trim(), $matches[2].Trim(), 'Process')
    }
}

if (-not $env:GHCR_OWNER) { throw "GHCR_OWNER must be set in $EnvFile." }
$Tag = if ($env:TAG) { $env:TAG } else { "latest" }
$Registry = "ghcr.io/$($env:GHCR_OWNER.ToLower())"

$env:NEXA_SERVICE_API_IMAGE = "$Registry/nexa-service-api:$Tag"
$env:NEXA_AUTH_APP_IMAGE = "$Registry/nexa-auth-app:$Tag"
$env:NEXA_MANAGER_APP_IMAGE = "$Registry/nexa-manager-app:$Tag"
$env:NEXA_HELP_APP_IMAGE = "$Registry/nexa-help-app:$Tag"
$env:NEXA_NOTIFY_API_IMAGE = "$Registry/nexa-notify-api:$Tag"
$env:NEXA_NOTIFY_WORKER_IMAGE = "$Registry/nexa-notify-worker:$Tag"
$env:NEXA_NOTIFY_APP_IMAGE = "$Registry/nexa-notify-app:$Tag"

if ($env:GHCR_TOKEN) {
    $env:GHCR_TOKEN | docker login ghcr.io -u $env:GHCR_OWNER --password-stdin
}

docker compose pull nexa-service-api nexa-auth-app nexa-manager-app nexa-help-app nexa-notify-api nexa-notify-worker nexa-notify-app
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
docker compose up -d --remove-orphans
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$CompletedAt = Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz'
Write-Host "Server containers started at $CompletedAt."
Write-Host "PUBLIC_ORIGIN=$env:PUBLIC_ORIGIN"
if ($env:HELP_UI_ORIGIN) {
    Write-Host "HELP_UI_ORIGIN=$env:HELP_UI_ORIGIN"
}
if ($env:NOTIFY_API_ORIGIN) {
    Write-Host "NOTIFY_API_ORIGIN=$env:NOTIFY_API_ORIGIN"
}
if ($env:NOTIFY_UI_ORIGIN) {
    $basePath = if ($env:NOTIFY_BASE_PATH) { $env:NOTIFY_BASE_PATH } else { "/" }
    Write-Host "NOTIFY_UI_ORIGIN=$env:NOTIFY_UI_ORIGIN (base path: $basePath)"
}
