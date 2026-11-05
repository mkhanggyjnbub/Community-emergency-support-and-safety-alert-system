# Statistics Management

Web: `SOS.Web/pages/statistics/statistics.html` and `statistics-detail.html`.
The sidebar entry, page access and both endpoints require Administrator with a STAFF login. Other roles receive 403; unauthenticated requests receive 401. Responses are marked no-store. System Log Activity is intentionally deferred.

## Endpoints

- `GET /api/statistics`: four overview cards with metrics, day series and comparison totals.
- `GET /api/statistics/{kind}`: metrics, distributions and paginated records. Kinds: `sos`, `users`, `rescue`, `false-sos`. Other kinds return 404.
- Query: `from=yyyy-MM-dd&to=yyyy-MM-dd`, inclusive calendar dates in Vietnam (UTC+7), `page=1&pageSize=20`.
- If dates are omitted, defaults to today and the preceding six days. Both dates must be provided together. Maximum 366 days; future dates, reversed dates and years before 2000 are rejected with 400. Page must be 1–1000000, pageSize 1–100.
- Persistence uses UTC half-open boundaries: Vietnam start midnight <= timestamp < midnight after To. SQL aggregates run before paging. Missing days are returned as zero. Records are sorted newest first, with a stable ID tie-breaker.
- Comparison uses the immediately preceding equal-length period. Percentage change is null when the prior total is zero; no infinite/100% growth is invented. Today is marked incomplete when included.
- Overview does not load detail record lists. Requests use cancellation tokens throughout, and Web aborts stale filter requests. No database schema changes or statistics write operations were added.

## Definitions

| Section | Date anchor | Counting and scope |
| --- | --- | --- |
| Daily SOS | `sos_request.triggered_at` | Each SOS once. Open = pending + active. Resolved share = currently resolved / all SOS triggered in range. Current status and danger level breakdowns, and trigger hour in UTC+7. This is not a rescue success rate. |
| Users | `app_user.created_at` | Trend, comparison and table count registrations in range. Total accounts, active account status, Supporter count, approved eKYC and average credibility are current snapshots across application users. Staff are excluded. Approved eKYC follows the existing account-management rule: any approved verification. No online-user/DAU claims are made. |
| Rescue | `rescue_request.assigned_at` | Each assignment once; multiple Supporters on one SOS are separate assignments. Completion share = currently completed / all selected assignments. Average response = RespondedAt minus AssignedAt, for accepted/en_route/arrived/completed assignments with non-negative elapsed time and a response timestamp. Pending/declined/cancelled assignments are excluded from response samples. Missing average is null. Top Supporters rank by completed assignments in this cohort, not by all-time points. |
| False SOS | linked SOS `triggered_at` | A distinct SOS qualifies through `violation_record.status=valid`, behavior code `CUSTOMER_FAKE_SOS`, and source report linked to that SOS. Repeated reports do not multiply counts. Share = qualifying distinct SOS / all SOS triggered in range. Automatic if any qualifying violation has no handling staff; otherwise Staff. Deducted points sum actual applied deductions on qualifying violations. Reclassified or restored violations may change historical figures because current records are used. No matching by editable behavior name or reason text. |

Detail returns `definition` explaining the scope beside the charts. Account and Supporter names are displayed as stored, through text nodes. Tables do not expose email, phone, addresses, tokens or evidence.

## Basic verification

- Service tests cover Vietnam midnight, default seven-day boundaries, prior-period boundaries, missing-day zero fill, no-baseline comparison and rejected ranges.
- HTTP tests cover Administrator/STAFF allowed and anonymous, Administrator/USER, Dispatcher, MapModerator and Supporter blocked for overview and detail.
- Web tests cover permission gating, date validation, safe name rendering, chart rendering, links preserving dates and table pagination.
- All four detail queries were verified against the existing database using a read-only connection inside a rolled-back transaction. No data or schema was changed.
- Desktop (1440px) and mobile (390px) were checked over HTTP with synthetic fixtures for layout, detail navigation, date filters, runtime errors and horizontal overflow.

Manual review: log in as Admin → Statistics; try Today / 7 days / 30 days / Custom, open each card, page the record table and compare the displayed scope with source records. A non-admin must not see the menu and cannot access the API directly.
