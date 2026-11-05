# Supporter registration: customer submission

Uses the manually applied Database/migrations/20261105_create_supporter_registration.sql. No automatic migration or database script execution is added.

GET /api/supporter-registrations/me returns isEkycVerified, canApply, role and the latest application (owner only).
POST /api/supporter-registrations accepts {reason: null | string}, optional trimmed text up to 1000 characters; returns HTTP 201 with a pending application.

Only active Customer accounts with an approved ekyc_verification may submit. Owner is read from JWT, never the request body. Existing Pending or approved applications block another submission. Rejected customers may submit a new application. A per-owner transaction lock and the existing partial unique index prevent concurrent Pending duplicates. Submission does not change user_type, supporter_status or scores. Administrator approval/rejection and Dispatcher read-only access are supported.

Web entry is next to eKYC in Profile; Mobile entry is below Identity verification in Profile. Both retrieve server eligibility on open, direct unverified users to eKYC and disable duplicate submissions. Reason text is rendered as plain text; there is no image upload.

After backend restart, refresh Web and rerun Flutter to pick up routes/providers. Manual cases: unverified account blocked by API; verified Customer creates Pending; duplicate request cannot create another Pending; Supporter/inactive account blocked; reason over 1000 rejected; another account sees only its own latest application. The source clean-install schema is synchronized with the existing migration. Staff permissions: Administrator and Dispatcher may list/view; only Administrator may approve/reject.

## FE-23.2 to FE-23.5
- FE-23.2 is View Supporter Registration Detail (formerly Status). User clients display the latest application details; GET /api/supporter-registrations/{id} also scopes USER requests to the owner.
- FE-23.3: GET /api/supporter-registrations?status=all|pending|approved|rejected&search=...&page=1&pageSize=20. Administrator/Dispatcher only. Pending first, then newest; status shown in every row.
- FE-23.4: POST /api/supporter-registrations/{id}/approve, Administrator only.
- FE-23.5: POST /api/supporter-registrations/{id}/reject, body {reason}, Administrator only; nonblank reason <=1000 required.
- Both decisions require a Pending record and record staff/time. Applicant role update and decision commit in the same owner-locked transaction. Approval rechecks active account/eKYC, changes Customer to active Supporter, relies on the existing initial-points DB trigger, and revokes old role sessions/tokens. An already-Supporter account is not reactivated or given a balance reset. Rejection preserves Customer role.
- Web sidebar: Supporter Registrations. Dispatcher sees details without review controls. No new migration is required; this uses the approved registration table and existing promotion trigger. If that trigger has not been applied on a particular database, apply the previously approved points setup separately; this feature never runs it automatically.
