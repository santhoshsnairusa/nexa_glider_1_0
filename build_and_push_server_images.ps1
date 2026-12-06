# Purpose: Build the API and React UI images and push them to GHCR.
# Requires GhcrOwner and GHCR_TOKEN; Tag and PublicOrigin configure the images.
param(
    [Parameter(Mandatory = $true)][string]$GhcrOwner,
    [string]$Tag = "latest",
    [string]$PublicOrigin = "http://localhost:5080",
    [string]$AuthOrigin = "http://localhost:5174",
    [string]$ManagerOrigin = "http://localhost:5173",
    [string]$HelpOrigin = "http://localhost:5175"
)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

$Registry = "ghcr.io/$($GhcrOwner.ToLower())"
$ServiceImage = "$Registry/nexa-service-api:$Tag"
$AuthImage = "$Registry/nexa-auth-app:$Tag"
$ManagerImage = "$Registry/nexa-manager-app:$Tag"
$HelpImage = "$Registry/nexa-help-app:$Tag"
$NotifyApiImage = "$Registry/nexa-notify-api:$Tag"
$NotifyWorkerImage = "$Registry/nexa-notify-worker:$Tag"
$NotifyAppImage = "$Registry/nexa-notify-app:$Tag"

if (-not $env:GHCR_TOKEN) {
    throw "GHCR_TOKEN environment variable is required."
}

$env:GHCR_TOKEN | docker login ghcr.io -u $GhcrOwner --password-stdin

docker build -f nexa_service_api/Dockerfile -t $ServiceImage nexa_service_api
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

docker build --build-arg "VITE_API_BASE_URL=$PublicOrigin" --build-arg "VITE_NEXA_HELP_URL=$HelpOrigin" -f nexa_auth_app/Dockerfile -t $AuthImage nexa_auth_app
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

docker build --build-arg "VITE_APP_SERVICE_URL=$PublicOrigin" --build-arg "VITE_AUTH_SERVICE_URL=$PublicOrigin" --build-arg "VITE_NEXA_APP_MANAGER_URL=$PublicOrigin" --build-arg "VITE_NEXA_HELP_URL=$HelpOrigin" -f nexa_manager_app/Dockerfile -t $ManagerImage nexa_manager_app
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

docker build --build-arg "VITE_HELP_ORIGIN=$HelpOrigin" --build-arg "VITE_APP_SERVICE_URL=$PublicOrigin" --build-arg "VITE_MANAGER_UI_URL=$ManagerOrigin" --build-arg "VITE_AUTH_UI_URL=$AuthOrigin" -f nexa_help_app/Dockerfile -t $HelpImage nexa_help_app
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

docker build -f nexa_notification_app/nexa_notify_api/Dockerfile -t $NotifyApiImage nexa_notification_app/nexa_notify_api
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

docker build -f nexa_notification_app/nexa_notify_api/Dockerfile.worker -t $NotifyWorkerImage nexa_notification_app/nexa_notify_api
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

docker build -f nexa_notification_app/nexa_notify_app/Dockerfile -t $NotifyAppImage nexa_notification_app/nexa_notify_app
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

docker push $ServiceImage
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
docker push $AuthImage
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
docker push $ManagerImage
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
docker push $HelpImage
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
docker push $NotifyApiImage
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
docker push $NotifyWorkerImage
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
docker push $NotifyAppImage
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Pushed:`n  $ServiceImage`n  $AuthImage`n  $ManagerImage`n  $HelpImage`n  $NotifyApiImage`n  $NotifyWorkerImage`n  $NotifyAppImage"
