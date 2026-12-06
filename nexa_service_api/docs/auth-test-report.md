# Authentication Test Report

## Executed

- Solution build: passed.
- Unit tests: passed.
- Integration tests: passed.
- Architecture tests: passed.
- Live EF connectivity: passed for both existing schemas.
- PostgreSQL schema presence: `nexa_auth` and `nexa_app_manager` confirmed.
- Docker image build: passed.
- Docker container startup: passed.
- `/health`: 200.
- `/health/ready`: 200.
- NuGet vulnerability scan: no vulnerable packages in any solution project.
- Full test suite: 33 passed, 0 failed.

## Mocked

- Google, Microsoft Entra and LinkedIn provider handlers were not exercised against live providers.
- SMTP delivery was mocked.
- Auth, account, token and audit mutation tests used isolated or fake repositories.
- No live registration, profile, password, role, audit or token rows were written during testing.

## Not executed

- Live OAuth callbacks and state/nonce/PKCE exchanges.
- Live SMTP delivery.
- Concurrent refresh against an isolated populated PostgreSQL database.
- Production database migrations or production writes.
- Penetration testing and external dependency runtime scanning.

## Performance baseline

- `/health` over 10 local samples: minimum 29.65 ms, average 34.32 ms, maximum 63.62 ms.
- Registration, login, refresh and effective permission resolution were not measured with an isolated benchmark; no performance improvement is claimed.
