@echo off
rem Purpose: Insert missing application lookup values into an existing NexaAuth database.
rem Requires a running PostgreSQL container and existing NexaAuth lookup tables; no schema migration is performed.
setlocal
cd /d "%~dp0"

if not defined NEXA_DB_CONTAINER set "NEXA_DB_CONTAINER=nexa-db"
set "NEXA_DB_RUNNING="
for /f "delims=" %%A in ('docker inspect -f "{{.State.Running}}" "%NEXA_DB_CONTAINER%" 2^>nul') do set "NEXA_DB_RUNNING=%%A"
if /i not "%NEXA_DB_RUNNING%"=="true" (
  echo Database container %NEXA_DB_CONTAINER% is missing or stopped. Start it and retry.
  exit /b 1
)

for /f "delims=" %%A in ('docker exec "%NEXA_DB_CONTAINER%" printenv POSTGRES_USER') do set "POSTGRES_USER=%%A"
for /f "delims=" %%A in ('docker exec "%NEXA_DB_CONTAINER%" printenv POSTGRES_DB') do set "POSTGRES_DB=%%A"
if not defined POSTGRES_USER (
  echo Cannot determine the database user from %NEXA_DB_CONTAINER%.
  exit /b 1
)
if not defined POSTGRES_DB (
  echo Cannot determine the database name from %NEXA_DB_CONTAINER%.
  exit /b 1
)
docker exec -i "%NEXA_DB_CONTAINER%" psql -U "%POSTGRES_USER%" -d "%POSTGRES_DB%" -v ON_ERROR_STOP=1 --single-transaction < "%~dp0nexa_auth_db\seed_application_lookups.sql"
if errorlevel 1 (
  echo Lookup update failed. Ensure the NexaAuth lookup tables exist.
  exit /b 1
)
echo Application lookup update completed.