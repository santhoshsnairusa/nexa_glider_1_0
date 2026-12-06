# NexaAuth API Compatibility Matrix

| NexaAuth Next.js operation | NexaService endpoint | Compatibility |
|---|---|---|
| Credentials authorize | `POST /api/auth/login` | Compatible credential contract; no session/token until application code is supplied |
| NextAuth provider routes | `/api/auth/external/{provider}/challenge`, `/api/auth/callback/{provider}` | New ASP.NET entry points; existing NextAuth routes remain unchanged |
| Issue application token | `POST /api/auth/token` | Compatible claims and HS256/issuer/audience defaults; bearer authentication required |
| Refresh token | `POST /api/auth/token/refresh` | Compatible payload and rotated response shape |
| Revoke token | `POST /api/auth/token/revoke` | Compatible body; session or refresh proof required |
| Logout | `POST /api/auth/logout`, `GET /api/auth/logout` | Compatible family revocation intent; NextAuth cookie logout remains separate |
| Local registration server action | `POST /api/auth/register` | New JSON API; IDs, status, role, application access and audit semantics preserved |
| Password reset | `POST /api/auth/forgot-password`, `POST /api/auth/reset-password` | Compatible 15-minute SHA-256 workflow and bcrypt cost-12 reset |
| Email verification | `POST /api/auth/verify-email`, `POST /api/auth/verify-email/resend` | Compatible verification-token shape; completion mapping requires approval |
| RBAC routes | `/api/auth/roles`, `/api/auth/users/{userId}/roles`, `/api/auth/users/{userId}/permissions` | Scope-aware compatibility; subscription scope remains disabled |
| Profile/account routes | `/api/auth/me`, `/api/auth/users/search`, `/api/auth/users/{userId}/status` | Profile fields limited to existing schema; no phone/preferences support |
| Audit route | `GET /api/auth/audit/search` | New paged/search API backed by existing `AuditLog` |

## Breaking or pending compatibility items

- NexaService external callbacks use NexaService public origins; Next.js callback URLs must not be changed without approval.
- Email-change completion needs an approved old/new-email token mapping.
- Live Google, Microsoft Entra and LinkedIn validation remains external-dependency pending.
- The NextAuth Auth.js cookie is not an API bearer JWT.
