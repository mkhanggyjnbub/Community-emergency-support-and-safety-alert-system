# Report API

This module implements report list, detail, creation and status updates using the
`report` table. Apply the prepared SQL scripts manually; the API does not run migrations.
Required: `20261102_add_sos_report_target.sql`, then `20261102_add_report_image.sql`.
The backend initializes first-time Supporters at 80 Support Points during promotion.
Apply `20261123_remove_supporter_points_trigger.sql` before deploying this implementation.
All routes require an active SOS application session; a Google ID token alone
cannot authorize these requests.

## List reports

`GET /api/report` requires `Administrator`, `Dispatcher` or `MapModerator` and `LoginType=STAFF`.

Query parameters:

| Parameter | Default | Accepted values |
|---|---|---|
| page | 1 | 1–1000000 |
| pageSize | 20 | 1–100 |
| status | All | pending, reviewing, valid, invalid |
| targetType | All | checkpoint, dangerous_route, danger_zone, sos, comment, app_user, staff |
| targetId | None | Non-empty UUID; requires targetType |

Example: `GET /api/report?status=pending&targetType=comment&page=1&pageSize=20`.
Results are sorted by `createdAt` descending, then `reportId` descending. The
`ApiResponse.data` object contains `items`, `totalCount`, `page`, `pageSize`, and
`totalPages`. Each item includes report/target IDs, target type, reason, status,
reporter ID/name, submission time, and available review fields. Existing reports
against user/staff targets can be listed, but this increment does not create them.
Reporter email, phone, password, and evidence files are not returned.

## Create report

`POST /api/report` requires `Customer` or `Supporter`, `LoginType=USER`, and a
currently active app_user record with that user type.

```json
{
  "behaviorId": "019a4000-0000-7000-8000-000000000002",
  "targetType": "checkpoint",
  "targetId": "019a4000-0000-7000-8000-000000000001",
  "reason": "The location information is incorrect."
}
```

Supported create targets: `checkpoint`, `dangerous_route`, `danger_zone`,
`sos`, `comment`. A map target must exist with status `approved`. A comment must be
`published`, belong to an approved map target, and not be authored by the
reporter. Unknown or inaccessible targets return the same unavailable response.
Reason is trimmed and must contain 1–1000 characters, matching the existing
comment report contract. Do not send reporter IDs, processing status, or review
metadata: these are server-controlled and are not request fields.

Success: HTTP 201, `ApiResponse.data` contains `reportId`, `targetType`, `targetId`,
`status: pending` (or `valid` when automatically approved), and server UTC `createdAt`. Pending message:
`Your report has been submitted and is pending review.`

The same reporter cannot create another active (`pending`/`reviewing`) report
for the same target, even through the alternate comment endpoint. New creation
is possible after the earlier report becomes terminal. A PostgreSQL transaction
advisory lock serializes duplicate checks and insertion across API instances;
no new constraint/table is installed. Target rows are locked during persistence
to protect availability checks from concurrent deletion/unpublishing.

Creation changes only the report record. It does not hide/delete the target,
resolve SOS, penalize an account, send notifications, or update credibility.

## Errors and limits

| Status | Meaning |
|---|---|
| 400 | Invalid target type/ID, reason, filter, or pagination |
| 401 | Missing/expired session, missing/invalid subject, or wrong login type |
| 403 | Role not allowed, missing user account, or inactive/ineligible reporter |
| 404 | Report target missing, unpublished, or inaccessible |
| 409 | Active duplicate or reporting one's own comment |
| 429 | Report submission limit exceeded |
| 500 | Unexpected persistence/server error; not a successful submission |

Both creation routes share the `reports` fixed-window limit: 10 requests per
authenticated account per minute per API process. Cross-process duplicate
protection is transactional; the request rate limiter itself is in-memory.

## View report detail

`GET /api/report/{reportId}` requires `Administrator`, `Dispatcher` or `MapModerator` and `LoginType=STAFF`.
HTTP 200 returns `ApiResponse.data` with:

- `report`: the report summary fields, including current `status` and
  `reviewedAt` to send back when updating.
- `target`: target type/ID, retained name/content/status, comment author and
  parent type/ID where applicable. `isAvailable` means the referenced row is
  present, not that it is public or approved. A retained soft-deleted comment
  remains available to the authorized reviewer. No evidence files, password
  hashes, contact information, exact locations, or raw audit metadata are exposed.
- `reviewerName`: the current reviewer's display name, if available.
- `allowedNextStatuses`: `reviewing` for pending; `valid, invalid` for reviewing;
  empty for terminal reports.
- `history`: at most 100 committed status events, newest first with an ID
  tiebreaker; previous status, new status, actor staff ID, note, and timestamp.
  Historical comment-review entries without a previous status return null for
  that field; they are not rewritten. This is a status history, not a full
  snapshot of all historical target content.

Missing report: HTTP 404. Reading detail does not change processing status.

## Update report status

`PATCH /api/report/{reportId}/status` requires `Administrator`, `Dispatcher` or `MapModerator` and
`LoginType=STAFF`. Reviewer identity comes from authenticated claims.

Start review using the state read from detail:

```json
{
  "status": "reviewing",
  "expectedStatus": "pending",
  "expectedReviewedAt": null
}
```

Conclude using the latest detail or update response; the timestamp below is an
example and must be replaced by the exact value returned by the server:

```json
{
  "status": "valid",
  "expectedStatus": "reviewing",
  "expectedReviewedAt": "2026-11-01T01:00:00Z",
  "reviewNote": "The submitted information has been confirmed."
}
```

Manual workflow: `pending -> reviewing -> valid/invalid`. Direct manual pending-to-conclusion,
same-state writes and reopening terminal reports return HTTP 409. A conclusion
requires a non-whitespace note of 1–1000 characters. Starting review permits an
optional note up to 1000 characters. Expected timestamps must be UTC (`Z`).
Both expected status and expected last-review time must match the locked report
row; a stale update returns HTTP 409 and the client must refresh. HTTP 200 returns
`reportId`, `status`, `reviewedByStaffId`, `reviewNote`, and persisted `reviewedAt`.
`reviewedAt` is the timestamp of the latest status update, including starting
review. PostgreSQL microsecond precision is preserved in the returned value.

The report update and a new `REPORT_STATUS_UPDATE` entry in the existing
`system_activity_log` are saved in one transaction. Existing history is retained.
Failure is not reported as success; audit and status changes commit together.
Valid review applies the credibility penalty described below. No SOS state changes, content removal or notifications are
performed. Current database cascade-delete behavior is unchanged.

## Existing comment endpoints

- `POST /api/comments/{commentId}/reports` keeps its existing request/response
  shape and now delegates to the shared create validation and persistence.
- `GET /api/report/comments` keeps its existing raw response shape/default
  pending filter; Administrator, Dispatcher and MapModerator require a STAFF identity.
- Existing `PATCH /api/report/{reportId}` comment review is restricted to
  Administrator, Dispatcher and MapModerator. It retains HTTP 204 on success but now requires `expectedStatus`
  and `expectedReviewedAt` in addition to status/reviewNote, and delegates to the
  same transition/concurrency checks. It cannot bypass the new workflow.
- The existing Web comment controls allow all three staff roles for report review; comment
  removal permission remains separate and unchanged. The comment service starts
  review before submitting a conclusion and sends the returned snapshot. Its
  active queue includes both pending and reviewing comment reports. A failed
  conclusion may leave a successfully started report in reviewing, ready to retry.

## Deliberately not implemented

Title, category, multiple attachments and direct user/staff report creation are not part of this request contract.

Database retention/cascade behavior remains unchanged. This increment does not
claim to preserve reports if existing target deletion workflows remove them.

## Optional report image and Web form

`POST /api/report/submit` accepts `multipart/form-data`: `targetType`, `targetId`,
`reason`, optional `image`. It uses the same authorization, duplicate checks and
rate limit as JSON creation. JSON `POST /api/report` remains available.

One JPG/JPEG or PNG, maximum 5 MB, is supported for checkpoint, route, zone and
SOS. The service validates size, extension, MIME and file signature before
uploading to Cloudinary. Comment reports omit the file (stored as null).
Failed persistence attempts clean up the uploaded image. The administrator detail
response adds nullable `imageUrl`; list fields remain unchanged.

SOS eligibility is checked against server UTC and rechecked under the target row
lock: resolved OR `TriggeredAt <= now - 1 hour`. Reporting does not resolve the SOS.

The Web map exposes a report flag on map-item detail cards and SOS popups.
Comment report flags open the same modal without a photo input. A successful
submission remains visible with a confirmation; failures preserve the reason.

New customer registrations (password or Google) and administrator-created users
receive credibility 100. The points SQL changes the default for future inserts
and initializes Supporter points to 100 on insert as Supporter or an actual role
transition to Supporter. It records the adjustment in support_point_history.
Existing users are not backfilled; ordinary profile edits never reset points.

The Web report form accepts camera captures only through getUserMedia and a canvas JPEG snapshot. It has no file picker. Camera access requires a secure browser context (HTTPS or localhost). This is a UI capture restriction; the API cannot cryptographically prove camera provenance of uploaded bytes.

## Administrator reported-account overview

- `GET /api/report/subjects?search=&role=&page=1&pageSize=20`
- `GET /api/report/subjects/{accountType}/{subjectId}?status=active&page=1&pageSize=20`

Both endpoints allow Administrator, Dispatcher and MapModerator with LoginType=STAFF. No schema changes are
needed for this overview. It uses the existing report/SOS/image mappings.

The overview includes only accounts with at least one pending/reviewing report.
Each row exposes subjectId, accountType, code, fullName, email, role, reportCount,
pendingCount, reviewingCount and lastReportedAt. Count = Pending + Reviewing.
Grouping, counts, descending count sort, tie breakers and pagination run in SQL,
not after fetching one page. Ties use most recent report first, accountType, ID.
Search matches name/email/code (case insensitive); role is an exact current role.

Attribution: direct user/staff report -> that account; checkpoint/route -> creator;
zone -> creator staff; comment -> author; SOS -> requester. Reporter and content
reviewer are not treated as the reported account. Missing/automatic owners are
one `unassigned` row with subjectId all-zero UUID, role/name Unassigned. Attribution
and roles reflect current stored ownership; no historic ownership snapshot is added.

Drilldown status defaults to `active` (pending + reviewing), and accepts pending,
reviewing, valid, invalid, all. Unassigned must use the all-zero ID; user/staff
must use a non-empty ID. Response uses the existing ReportListResponse envelope.
Administrator detail/status endpoints retain their existing optimistic concurrency
checks. Concluding a report updates the overview on refresh and removes that
report from the active count. Reports remain available through terminal-status
filters while an account's active drilldown is open.

Web: `/pages/report/report-management.html`, sidebar entry for Administrator, Dispatcher and MapModerator.
The detail dialog shows reason, reported content, optional photo, review note,
status history and allowed next states. A 409 disables re-submission until reload.

## Violation behavior selection on creation

New submissions through `POST /api/report` and `POST /api/report/submit` require
`behaviorId` (non-empty UUID). The multipart endpoint accepts it alongside the
existing targetType, targetId, reason and optional camera image.

The Web form loads all pages of active `GET /api/violation-behaviors` entries.
Users must select one behavior before entering a description or capturing a
photo. Loading/empty/error states block submission, with retry on load failure.
Labels are English; behavior names/descriptions are displayed exactly from DB.

The backend resolves behaviorId in the existing catalog and rejects inactive or
missing entries. It stores `BehaviorName - trimmed user description` in
`report.reason`, using the canonical server-side behavior name. Total stored
length is limited to 1000 characters; the form reduces the description limit
by the selected name length and separator. No text is silently truncated.
No schema changes are required. Review permissions and automatic credibility deductions follow the workflow below.

Legacy Mobile comment reporting through `/api/comments/{id}/reports` retains
its reason-only contract until its own behavior-selection UI is updated. New
Web comment reports use the shared submit endpoint and require behaviorId.
The selected ID is validated for creation but is not added as a new report DB
column. Later enforcement must use an explicit BehaviorId/PenaltyId linked by
ViolationRecord.SourceReportId, not infer a penalty from the reason string.

## Report participant mini profiles

`GET /api/report/{reportId}/profiles/{participant}` accepts reporter or reviewer.
It uses the same three-role / STAFF authorization as report detail. Profiles
are scoped to that report; arbitrary account IDs are not accepted. Missing report
or reviewer returns 404. The minimal response includes accountId, accountType,
fullName, avatarUrl, role, address, nullable isVerified, and normalized status.
Reporter verification uses approved eKYC records. Staff eKYC is not applicable
(isVerified=null); staff private contact details are not returned.

The detail UI hides Report ID but retains it internally for requests/concurrency.
Reported by and Reviewed by open the existing shared mini-profile dialog above
the detail dialog. An unreviewed report displays a dash without a profile button.

## Report actions and target inspection

The overview displays name, email, role, active report count and actions; code,
pending count and reviewing count remain in the API but are hidden in the table.
Status updates use direct transition buttons with confirmation, retaining the
pending -> reviewing -> valid/invalid workflow and mandatory conclusion notes.
A conflict displays a contextual Refresh details action; no default Reload button.

`GET /api/report/{reportId}/target` allows Administrator, Dispatcher and
MapModerator staff to inspect only the reported target. It does not grant report
status-update permission. The existing target DTO adds optional latitude/longitude
for reported SOS locations, loaded within this authorized endpoint.

View target opens `/pages/map/map.html?reportId=...` in a new tab. Map loads the
authorized target, focuses the matching checkpoint/route/zone and opens its detail
panel. A comment opens its parent map object with the specific reported comment
shown in context. SOS opens its stored location even if it is no longer active.
Unavailable/deleted map items produce an explicit message rather than focusing
an unrelated object. No coordinates or user content are placed in the link URL.

Status history is stored in system_activity_log (entity_type=report,
entity_id=reportId, action_code=REPORT_STATUS_UPDATE, result=success).
actor_staff_id identifies the reviewer; metadata jsonb stores previousStatus,
status and reviewNote; created_at is the transition timestamp. The report table
holds only the current status/reviewed_by_staff_id/review_note/reviewed_at snapshot.
No schema change is required for the history UI.

Target links also carry `#reportId=...`. The map reads query or fragment context;
this preserves automatic target opening when a static host redirects `.html` to
a clean URL while discarding its query string. Links still open in a new tab.

## Valid review and credibility deduction

Administrator temporarily retains full report review permissions for testing, alongside Dispatcher and MapModerator. All require a STAFF session. Catalog management remains Administrator-only.

For a user-owned target, `PATCH /api/report/{id}/status` with `status=valid` requires `behaviorId` and `penaltyId`. Web also sends `expectedCredibilityDeduction`, so a changed penalty amount requires refreshing and confirming again. Only active penalties belonging to the active behavior are accepted. New reports preserve the chosen behavior ID in `REPORT_CREATED` activity metadata; reviewers cannot substitute it. Legacy reports require an explicit behavior selection.

The transaction updates report status, deducts at most the available credibility points, creates `violation_record` and `credibility_history`, and writes the audit entry together. The response/detail includes `penalty` with actual deducted points, remaining balance, violation record ID, and duplicate/skip outcome. Invalid reports do not deduct points. Targets without a user credibility balance are concluded without deductions.

A transaction advisory lock plus unique history idempotency key prevents multiple deductions for the same owner + target object ID + behavior ID, even across different reports. Different target IDs represent different incidents. Repeated Valid reports remain auditable but return `alreadyApplied=true`. Reusing the same content ID after editing still counts as the same incident under this rule.

This workflow deducts credibility only; it does not apply suspension fields from the penalty. Automatic decisions require nullable violation_record.handled_by_staff_id. Web comment review opens Report Management to select the penalty before concluding Valid.
## Account queue views

`GET /api/report/subjects?view=active` (default) only returns accounts with at least ten Pending/Reviewing reports. Counts and ordering are computed in PostgreSQL before paging. `view=valid` returns accounts with Valid reports, without the ten-report minimum. The Web Needs review / Approved reports tabs use these respective views and open the matching status in account drilldown.

## Automatic decisions at report creation

Creation now serializes all submissions/conclusions for the same target. In the same transaction it saves the report + canonical behavior ID audit, counts distinct reporters of Pending/Reviewing/Valid reports for that exact target + behavior, and automatically concludes the group's pending reports when the count reaches three. Invalid reports do not contribute. No reason-string matching is used, so legacy reports without a recorded behavior ID remain available for manual review and do not count toward automatic grouping.

The behavior must have exactly one active penalty; missing/ambiguous configuration rejects the triggering submission with a configuration error and rolls back the entire transaction. No arbitrary penalty is chosen. The same ledger idempotency key is shared with manual conclusions, so the object + behavior is penalized once regardless of report count or concurrent reviews. Automatic violations have NULL handled_by_staff_id; audit metadata records automatic=true, and detail displays System as reviewer.

Checkpoint, dangerous_route and danger_zone are archived; comments are hidden. Existing normal public map/comment queries exclude these statuses. SOS hiding remains deferred; rescue status and location remain unchanged. Archiving does not delete report targets or evidence. Map clients obtain the updated visibility on their next refresh; no new realtime removal event is added here.

SOS is a separate immediate path: an active Supporter with an accepted/en_route/arrived/completed rescue request for that SOS may report it once it is resolved or at least 15 minutes after TriggeredAt. This automatically concludes matching reports and applies the unique behavior penalty without waiting for three reporters. Both service validation and transactional persistence recheck eligibility. Merely being assigned pending, or declining, is insufficient.

`Database/migrations/20261103_report_automation_prerequisites.sql` only makes violation_record.handled_by_staff_id nullable for system decisions. The user ran this script and read-only verification confirmed nullable=YES. No SOS column or penalty index was added. Admin retains manual review permissions.

### Realtime report lists

The existing safety-alerts SignalR hub sends `ReportChanged` invalidations to the authorized staff account-management group (Administrator, Dispatcher, MapModerator) after report transactions commit. No report content or personal data is broadcast. Web reloads the current list through the authorized REST endpoints, retaining applied filters, tab and pagination; reconnect and visibility restoration resynchronize the list. Open review forms are not replaced by background updates.
