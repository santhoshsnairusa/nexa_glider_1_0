# AUTH-001 - Authentication Inventory and Entity Mapping

## Scope

- Inventory NexaAuth authentication flows and API contracts.
- Map existing PostgreSQL identity entities into Domain and EF Core.
- Document bcrypt, JWT, refresh-token and verification-token compatibility.
- Inventory Google, Microsoft Entra ID and LinkedIn provider configuration.

## Acceptance criteria

- Auth domain entities and enums exist without implementing login or registration behavior.
- AuthDbContext maps every existing NexaAuth authentication table and key relationship.
- Password and token formats are documented with no exposed secrets or raw token values.
- Authentication migration strategy is documented.
- Existing Next.js auth remains unchanged.
- No migration or data change is executed.
- Solution builds and applicable tests pass.
