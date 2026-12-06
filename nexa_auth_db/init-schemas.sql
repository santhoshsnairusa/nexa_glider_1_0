-- Purpose: Initialize the Auth and App Manager PostgreSQL schemas on a new database.
-- Warning: Grants privileges on both schemas to PUBLIC.
CREATE SCHEMA IF NOT EXISTS nexa_auth;
CREATE SCHEMA IF NOT EXISTS nexa_app_manager;

-- Ensure permissions across roles and public
GRANT ALL PRIVILEGES ON SCHEMA nexa_auth TO PUBLIC;
GRANT ALL PRIVILEGES ON SCHEMA nexa_app_manager TO PUBLIC;
