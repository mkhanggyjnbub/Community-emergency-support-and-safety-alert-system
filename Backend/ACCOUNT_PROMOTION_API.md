# Promote Customer to Supporter

`PUT /api/account/{code}/supporter` (no request body)

Requires an authenticated Administrator staff session (StaffAccountManagement policy).
`code` is the user's ConnectionCode, not a staff code or UUID.

- 200: data includes userId, code, role, supporterStatus, changed.
- 404: User account not found.
- 409: account inactive or role is not Customer/Supporter.
- 401/403: authentication/authorization failure.

Active Customers become active Supporters. Existing credibility is preserved.
Current device sessions and authentication challenges are revoked; sign in again
for fresh role claims. A repeated request on an active existing Supporter returns
changed=false, preserving its Supporter status and points.

The backend grants 80 Support Points and records `account_initialization` in the same
transaction as role promotion or application approval when the account has no
Supporter performance record. Existing balances are preserved.

Before deploying this implementation, apply
`Database/migrations/20261125_align_support_point_history_constraints.sql`.
The Backend is the sole owner of initial Support Point creation; the migration removes
the legacy database trigger so a role change cannot create a second history entry.
This API does not run SQL migrations.
The service serializes promotion using the same owner lock as authentication
and account mutations. No demotion, bulk upgrade or frontend is included.
