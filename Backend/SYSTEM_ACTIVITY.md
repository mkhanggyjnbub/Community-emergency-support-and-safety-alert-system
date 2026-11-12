# View System Log Activity

Administrator STAFF accounts only: GET /api/systemlog.
Web sidebar: System Activity, pages/system-log/system-log.html.
No schema migration: uses existing system_activity_log and its time/entity indexes.

Query: from/to (ISO timestamps, from inclusive and to exclusive), entityType, result,
search (actor name, action code, target UUID or request UUID), page, pageSize.
Defaults: last 7 days, 20 rows. Maximum 366-day range and 100 rows/page.
UI uses Vietnam dates/times, inclusive date selection converted to an exclusive next-day boundary.
No write/delete API is exposed for logs; viewing the log does not recursively log itself.

Business events are appended by ActivityLogInterceptor to the SAME SaveChanges transaction as
SOS, rescue assignments, checkpoints, routes, zones and comments. It records creation, update,
status change, archive/delete, Dispatcher requests and Supporter responses. Existing domain log
rows (e.g. comment moderation) are preserved and correlated instead of duplicated.
Only committed backend SOS creation produces SOS_CREATED. Countdown/cancellation before sending
has no backend event. Retrying an unchanged SOS does not create another creation event.

SystemActivityMiddleware records operational POST/PUT/PATCH/DELETE outcomes for those controllers,
including validation, forbidden and server failures. Successful requests with an already committed
correlated domain event do not get an extra request row. Successful no-change/replay requests get
an explicit *_REQUEST event. GET polling, image downloads and map browsing are not logged.
Request audit persistence uses a fresh scope; a failed operation is never inadvertently saved again.
If audit storage itself is unavailable, the response is preserved and a safe diagnostic is emitted.
No durable fallback queue is implemented for such request-failure logs.

Actors come from authenticated claims. Background events have no user/staff actor. Request IDs are
server-generated. New metadata contains field NAMES, allowlisted status values, operation source,
HTTP status/method only. It never captures request/response bodies, query text, IP addresses,
coordinates, messages, comment contents, photos, passwords or tokens. Legacy metadata stays in DB
but is not returned by this API. No raw metadata is exposed to the browser.

Survey: no implemented Supporter -> Dispatcher reinforcement-request workflow was found.
This feature does not invent such a workflow. Add its target to the audit mapping when implemented.

Limits: direct SQL changes and ExecuteUpdate/ExecuteDelete bypass EF SaveChanges interception.
Existing report automation has its own report history, visible through All types/Report; bulk
changes to map targets made outside their ordinary repositories are not additional entity events.
Existing rows are shown, but historical missing events are not backfilled. No retention/purge job
or external tamper-proof/WORM archive was added.

Manual review:
1. Cancel SOS during countdown: no SOS_CREATED. Send it: exactly one creation event.
2. Retry the same SOS: no extra SOS_CREATED; request replay can appear as *_REQUEST.
3. Create/edit/delete map objects/comment and change moderation status; inspect actor/time/result.
4. Dispatcher assigns, Supporter accepts/declines: inspect corresponding rescue events.
5. Invalid/forbidden operation: failure/denied event without message/payload leakage.
6. Dispatcher/Supporter/Customer requests log API: 403; Administrator STAFF: 200.
7. Date/type/result/search filters, next/previous, empty state and retry after API failure.
