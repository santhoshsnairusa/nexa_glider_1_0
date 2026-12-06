# Contract Gaps Requiring Approval

- Application type/category CRUD endpoints are not inventoried as a complete centralized API contract.
- Subscriber model may span NexaAuth and NexaAppManager; ownership of registration, approval and allocation must be confirmed.
- Subscription approval authority, states and notification behavior require backend contract confirmation.
- Tenant dashboard and subscriber dashboard permissions are not defined in one frontend role matrix.
- NexaAuth has permission and role policies; App Manager route authorization may use separate identity checks and must be aligned.
- Refresh-token storage is browser-local in the NexaAuth app; this frontend must follow the approved secure-session strategy.
- Live contract fixtures and backend environment URLs are required before UI-002.

No backend schema or production data changes are proposed.
