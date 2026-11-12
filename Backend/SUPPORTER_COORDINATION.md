# Supporter coordination

The manual coordination flow keeps automatic dispatch radii and its worker unchanged. RescueService acceptance shares the Supporter reservation rule.
No schema migration is needed; it uses rescue_request and the existing active-pair unique index.

Dispatcher-only web page: pages/supporters/supporters.html (sidebar: Supporters).
- GET /api/supporters?search=&status=&available=&page=1&pageSize=20
- GET /api/supporters/nearby?latitude=10&longitude=106&radiusKm=5
- Alternatively provide sosRequestId and radiusKm; coordinates are resolved from the SOS on the server.
- GET /api/supporters/active-sos (latest 200 active SOS)
- GET /api/supporters/assignments?sosRequestId=...
- POST /api/supporters/assignments { sosRequestId, supporterId, radiusKm }

Supporter-only:
- GET /api/support-assignments/me (current user's pending requests for active SOS)
- POST /api/support-assignments/{assignmentId}/respond { accept: true|false }

Search requires active account, active Supporter, availability, a location captured within 6 minutes,
and no pending/accepted/en_route/arrived rescue for an active SOS. Distances are Haversine straight-line km,
not driving distance. Radius must be finite, >0 and <=100 km. Caller coordinates are not persisted.
Account list availability is the user's switch; location freshness is shown separately.

Assignment rechecks eligibility/radius against the current SOS location. Multiple Supporters may
be requested for one SOS. An existing active SOS/Supporter pair is returned without another insert.
After decline a new explicit request may be sent. New writes serialize by Supporter with the existing
transaction/advisory-lock unit of work. Notification and pending assignment are stored atomically.
The Supporter owner comes from JWT, never from the body. Foreign assignment IDs return 404.
Accept/decline is terminal and idempotent for the same answer. Accept rechecks availability/busy state.
Closed SOS cannot be accepted. Pending, accepted, en_route and arrived assignments on an active SOS reserve the Supporter; Dispatcher candidates exclude them. Automatic acceptance uses the same Supporter lock and busy check, preventing concurrent assignment to different SOS requests. Declined/cancelled/completed assignments and closed SOS do not reserve the Supporter.

Mobile Rescue shows a separate Dispatcher requests panel. It polls every 15 seconds while resumed,
refreshes on return, and permits responses only after the backend has confirmed the online session.
No offline outbox is used for assignment decisions. The Dispatcher refreshes responses on the page.

Manual checks:
1. Dispatcher sees Supporters; Admin/Customer cannot open its APIs.
2. Available Supporter in radius appears; unavailable/stale/busy/outside-radius does not.
3. Send requests to two different Supporters for the same SOS; both see their own request.
4. Accept one and decline the other; refresh Dispatcher responses.
5. Double-submit returns one active assignment; another user cannot answer it.
6. Close SOS, then try accepting an old pending request; expect conflict.
7. Switch/logout during a Mobile request; previous account results must not appear.

Limits: active SOS/assignment views return latest 200; this is not a background push-delivery guarantee.
Automatic dispatch radius rules are unchanged; automatic acceptance now honors the shared busy rule.
Realtime notification is attempted after commit; failure leaves the persisted inbox/request available.
