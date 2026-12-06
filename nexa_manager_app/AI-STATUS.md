# AI Status

> Historical status copied from the original workspace. The root `AI-STATUS.md` is the current handoff for this project; do not rely on the older completion, migration, database or test claims below without re-verification.

- Phase: Application Lookups and Owner Selection
- Status: In progress; not ready for deployment
- Completed: Added three lookup category seed definitions; changed NexaAuth lookup value tie-breaking to base display name; central registration defaults a blank owner to the authenticated creator
- Build: Standalone frontend and NexaAuth production builds passed; central API projects built with the registration tests. NexaAuth build skips type validation.
- Verification: Frontend build passed; application service 2 tests passed; runtime config 3 tests passed; central API 13 focused tests passed.
- Typecheck: NexaAuth standalone typecheck failed on existing next.config.ts eslint configuration and testMail.ts unknown error handling.
- Tests: NexaAuth seeder 12 passed and lookup service 11 passed; central registration filter 9 passed
- Registry UX: Saved applications now appear in the registry through the bearer-authorized central list endpoint; successful creates prepend the returned record to TanStack cache and show a Snackbar with name and application code/ID.; scoped paginated owner search and audited owner changes are not complete. Existing owner editing is currently disabled in the standalone UI.
- Blockers: Application storage lacks separate fields for all three lookup IDs; schema changes require approval. Authentication differs between the existing NexaAuth cookie lookup routes and the central bearer API.
- Security: The existing registration path does not validate that an explicitly selected owner is active or in scope; do not treat owner assignment as complete. App Manager no longer queries the NexaAuth database directly for owner validation.
- Database: Prisma schema and additive migration SQL now include nullable application lookup-ID fields. No migration or seed was executed against live PostgreSQL.
- Inventory documents: documents/LOOKUP_OWNER_INVENTORY.md, documents/LOOKUP_OWNER_TASKS.md
