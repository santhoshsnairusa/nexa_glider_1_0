@echo off
rem Purpose: Deploy the local UI and API stack using the existing nexa-db container.
rem Stops all running Docker containers, restarts nexa-db, seeds missing lookup values,
rem and applies additive idempotent onboarding and sales-request schema scripts.
rem Requires Docker, the existing database network, and initialized NexaAuth lookup tables.
setlocal

cd /d "%~dp0"

if not exist .env (
  copy .env.example .env >nul
  echo Created .env from .env.example.
)

docker inspect nexa-db >nul 2>&1
if errorlevel 1 (
  echo Cannot find nexa-db. Start Docker and restore the existing database container before deploying.
  exit /b 1
)
docker ps -q >nul
if errorlevel 1 (
  echo Cannot list Docker containers. Check that Docker is running.
  exit /b 1
)
echo Stopping all running Docker containers...
for /f "delims=" %%i in ('docker ps -q') do (
  docker stop %%i
  if errorlevel 1 exit /b 1
)

set "NEXA_DB_RUNNING="
for /f "delims=" %%A in ('docker inspect -f "{{.State.Running}}" nexa-db 2^>nul') do set "NEXA_DB_RUNNING=%%A"
if not defined NEXA_DB_RUNNING (
  echo Cannot find nexa-db. Start Docker and restore the existing database container before deploying.
  exit /b 1
)
if /i not "%NEXA_DB_RUNNING%"=="true" (
  echo Starting the existing nexa-db container...
  docker start nexa-db >nul
  if errorlevel 1 (
    echo Failed to start nexa-db. Check Docker logs for details.
    exit /b 1
  )
)
set "NEXA_DB_RUNNING="
for /f "delims=" %%A in ('docker inspect -f "{{.State.Running}}" nexa-db 2^>nul') do set "NEXA_DB_RUNNING=%%A"
if /i not "%NEXA_DB_RUNNING%"=="true" (
  echo nexa-db stopped after starting. Check Docker logs for details.
  exit /b 1
)
for /f "delims=" %%A in ('docker exec nexa-db printenv POSTGRES_USER') do set "POSTGRES_USER=%%A"
for /f "delims=" %%A in ('docker exec nexa-db printenv POSTGRES_PASSWORD') do set "POSTGRES_PASSWORD=%%A"
for /f "delims=" %%A in ('docker exec nexa-db printenv POSTGRES_DB') do set "POSTGRES_DB=%%A"
if not defined POSTGRES_USER exit /b 1
if not defined POSTGRES_PASSWORD exit /b 1
if not defined POSTGRES_DB exit /b 1
docker exec nexa-db pg_isready -U "%POSTGRES_USER%" -d "%POSTGRES_DB%" -t 30 >nul
if errorlevel 1 (
  echo PostgreSQL is not ready. Check the database logs and retry deployment.
  exit /b 1
)
echo Seeding application lookup values...
docker exec -i nexa-db psql -U "%POSTGRES_USER%" -d "%POSTGRES_DB%" -v ON_ERROR_STOP=1 --single-transaction < "%~dp0nexa_auth_db\seed_application_lookups.sql"
if errorlevel 1 (
  echo Application lookup seeding failed. Ensure the NexaAuth lookup tables exist.
  exit /b 1
)
echo Applying additive subscriber/tenant onboarding schema...
docker exec -i nexa-db psql -U "%POSTGRES_USER%" -d "%POSTGRES_DB%" -v ON_ERROR_STOP=1 --single-transaction < "%~dp0nexa_auth_db\add_subscriber_tenant_onboarding.sql"
if errorlevel 1 (
  echo Subscriber/tenant onboarding schema update failed.
  exit /b 1
)
echo Applying additive sales requests schema...
docker exec -i nexa-db psql -U "%POSTGRES_USER%" -d "%POSTGRES_DB%" -v ON_ERROR_STOP=1 --single-transaction < "%~dp0nexa_auth_db\add_sales_requests.sql"
if errorlevel 1 (
  echo Sales requests schema update failed.
  exit /b 1
)
echo Applying additive NexaNotify schema...
docker exec -i nexa-db psql -U "%POSTGRES_USER%" -d "%POSTGRES_DB%" -v ON_ERROR_STOP=1 --single-transaction < "%~dp0nexa_auth_db\add_nexa_notify.sql"
if errorlevel 1 (
  echo NexaNotify schema update failed.
  exit /b 1
)
echo Seeding NexaNotify configuration for nexa_app_manager sales requests...
docker exec -i nexa-db psql -U "%POSTGRES_USER%" -d "%POSTGRES_DB%" -v ON_ERROR_STOP=1 --single-transaction < "%~dp0nexa_auth_db\seed_nexa_notify_app_manager.sql"
if errorlevel 1 (
  echo NexaNotify app_manager seed failed.
  exit /b 1
)
for /f "delims=" %%A in ('powershell -NoProfile -Command "[uri]::EscapeDataString($env:POSTGRES_USER)"') do set "POSTGRES_USER_URL=%%A"
for /f "delims=" %%A in ('powershell -NoProfile -Command "[uri]::EscapeDataString($env:POSTGRES_PASSWORD)"') do set "POSTGRES_PASSWORD_URL=%%A"
for /f "delims=" %%A in ('powershell -NoProfile -Command "[uri]::EscapeDataString($env:POSTGRES_DB)"') do set "POSTGRES_DB_URL=%%A"
if not defined POSTGRES_USER_URL exit /b 1
if not defined POSTGRES_PASSWORD_URL exit /b 1
if not defined POSTGRES_DB_URL exit /b 1

docker compose -f docker-compose.local-reuse.yml up -d --build
if errorlevel 1 exit /b %errorlevel%

set "COMPLETED_AT=%DATE% %TIME%"
for /f "delims=" %%A in ('powershell -NoProfile -Command "Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz'" 2^>nul') do set "COMPLETED_AT=%%A"

echo Local deployment completed at %COMPLETED_AT%.
echo Auth UI:     http://localhost:5184
echo Manager UI:  http://localhost:5183
echo Public UI:   http://localhost:5183/products/index.html
echo Help Portal: http://localhost:5185
echo Notify UI:   http://localhost:5186
echo .NET API:    http://localhost:5081
echo Notify API:  http://localhost:5091 (Swagger: http://localhost:5091/swagger)
echo PostgreSQL:  existing nexa-db container
echo Completed:   %COMPLETED_AT%
