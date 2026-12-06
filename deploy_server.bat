@echo off
rem Purpose: Pull base images, build, and start the server Compose stack on Windows.
rem Requires a configured .env; does not initialize or migrate the database.
setlocal

cd /d "%~dp0"

if not exist .env (
  echo Missing .env. Copy .env.example and configure production values first.
  exit /b 1
)

findstr /b /c:"JWT_PRIVATE_KEY=" .env >nul || (
  echo JWT_PRIVATE_KEY must be configured in .env for server deployment.
  exit /b 1
)

findstr /x /c:"JWT_PRIVATE_KEY=replace-with-a-secret-at-least-32-characters" .env >nul && (
  echo JWT_PRIVATE_KEY must be replaced for server deployment.
  exit /b 1
)

findstr /b /c:"PUBLIC_ORIGIN=" .env >nul || (
  echo PUBLIC_ORIGIN must be configured in .env.
  exit /b 1
)

findstr /x /c:"NOTIFY_SECRET_ENCRYPTION_KEY=replace-with-a-secret-at-least-32-characters" .env >nul && (
  echo NOTIFY_SECRET_ENCRYPTION_KEY must be replaced for server deployment.
  exit /b 1
)

for /f "usebackq tokens=1,* delims==" %%A in (`findstr /b /c:"PUBLIC_ORIGIN=" .env`) do set "PUBLIC_ORIGIN=%%B"
set "AUTH_UI_ORIGIN=http://localhost:5174"
for /f "usebackq tokens=1,* delims==" %%A in (`findstr /b /c:"AUTH_UI_ORIGIN=" .env 2^>nul`) do set "AUTH_UI_ORIGIN=%%B"
set "MANAGER_UI_ORIGIN=http://localhost:5173"
for /f "usebackq tokens=1,* delims==" %%A in (`findstr /b /c:"MANAGER_UI_ORIGIN=" .env 2^>nul`) do set "MANAGER_UI_ORIGIN=%%B"
set "HELP_UI_ORIGIN=http://localhost:5175"
for /f "usebackq tokens=1,* delims==" %%A in (`findstr /b /c:"HELP_UI_ORIGIN=" .env 2^>nul`) do set "HELP_UI_ORIGIN=%%B"
set "NOTIFY_API_ORIGIN=http://localhost:5090"
for /f "usebackq tokens=1,* delims==" %%A in (`findstr /b /c:"NOTIFY_API_ORIGIN=" .env 2^>nul`) do set "NOTIFY_API_ORIGIN=%%B"
set "NOTIFY_UI_ORIGIN=http://localhost:5176"
for /f "usebackq tokens=1,* delims==" %%A in (`findstr /b /c:"NOTIFY_UI_ORIGIN=" .env 2^>nul`) do set "NOTIFY_UI_ORIGIN=%%B"
set "NOTIFY_BASE_PATH=/"
for /f "usebackq tokens=1,* delims==" %%A in (`findstr /b /c:"NOTIFY_BASE_PATH=" .env 2^>nul`) do set "NOTIFY_BASE_PATH=%%B"
set "NOTIFY_API_PATH_BASE=/"
for /f "usebackq tokens=1,* delims==" %%A in (`findstr /b /c:"NOTIFY_API_PATH_BASE=" .env 2^>nul`) do set "NOTIFY_API_PATH_BASE=%%B"
set "ALLOWED_EMBED_ORIGINS="
for /f "usebackq tokens=1,* delims==" %%A in (`findstr /b /c:"ALLOWED_EMBED_ORIGINS=" .env 2^>nul`) do set "ALLOWED_EMBED_ORIGINS=%%B"

set ASPNETCORE_ENVIRONMENT=Production
set RUNTIME_ENV=production

docker compose pull --ignore-buildable
if errorlevel 1 exit /b %errorlevel%
docker compose up -d --build --remove-orphans
if errorlevel 1 exit /b %errorlevel%

set "COMPLETED_AT=%DATE% %TIME%"
for /f "delims=" %%A in ('powershell -NoProfile -Command "Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz'" 2^>nul') do set "COMPLETED_AT=%%A"

echo Server deployment completed at %COMPLETED_AT%.
echo PUBLIC_ORIGIN=%PUBLIC_ORIGIN%
echo AUTH_UI_ORIGIN=%AUTH_UI_ORIGIN%
echo MANAGER_UI_ORIGIN=%MANAGER_UI_ORIGIN%
echo HELP_UI_ORIGIN=%HELP_UI_ORIGIN%
echo NOTIFY_API_ORIGIN=%NOTIFY_API_ORIGIN% (path base: %NOTIFY_API_PATH_BASE%)
echo NOTIFY_UI_ORIGIN=%NOTIFY_UI_ORIGIN% (base path: %NOTIFY_BASE_PATH%)
if defined ALLOWED_EMBED_ORIGINS (
  echo ALLOWED_EMBED_ORIGINS=%ALLOWED_EMBED_ORIGINS%
) else (
  echo ALLOWED_EMBED_ORIGINS=^<none^>
)
echo Completed: %COMPLETED_AT%
echo Database setup/migrations remain explicit: run additive scripts under nexa_auth_db\ (including seed_application_lookups.sql, add_subscriber_tenant_onboarding.sql, add_sales_requests.sql, and add_nexa_notify.sql) if not yet applied.
