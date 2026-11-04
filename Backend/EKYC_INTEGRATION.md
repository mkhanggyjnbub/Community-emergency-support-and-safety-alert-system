# Identity verification (VNPT / Mock)

## Current workflow
Authenticated Customer/Supporter gives consent, captures ID front/back and selfie, creates a server session, uploads photos and polls its result. There is no staff review workflow, review endpoint or review page.

VNPT performs the configured five checks. Automatic verification uses the agreed application rule: a VNPT session with processingState=completed and checkOutcome=Passed is saved with status=approved and decisionState=approved. Passed requires all five recognized successful results and no provider error. There is no additional configuration gate. The adapter mapping remains based on observed sample responses, not a complete official tenant specification. OCR or HTTP 200 alone cannot verify an account. Unknown results remain Inconclusive. Mock is always DemoOnly, never approved.

## Existing database only - no migration
Do not run the previous eKYC migration proposal. It has been removed. No new columns, indexes or constraints are needed, and no SQL has been executed by this implementation.

- `verification_id`: server-generated session ID.
- `app_user_id`: authenticated owner.
- `provider_reference`: opaque application idempotency reference `sos-ekyc/v1/{provider}/{requestId}` (not a VNPT-issued reference).
- `document_reference`: versioned safe session/result summary (`sos-ekyc-summary/v1:` JSON). Contains provider, processing/decision states, allowlisted step verdicts/error codes, opaque request ID, consent version/time, completion/lease times. It contains no document number, OCR text, image URL, raw provider JSON or biometric template.
- `status`: existing pending/processing/approved/rejected values. An inconclusive/error/demo session remains pending; this does not mean awaiting manual review.
- `submitted_at`: request time; `rejection_reason`: safe fixed failure explanation.
- Existing `reviewed_at` and `reviewed_by_staff_id` remain in the schema for compatibility, but new sessions do not use them. Existing legacy records/references are preserved.

Session helpers are NotMapped properties; EF only queries existing columns. PostgreSQL per-user advisory transaction locks serialize create/claim/completion across backend instances, enforce idempotency and limits, and reject stale completions. No frontend user ID is accepted.

## Configuration
Use dotnet user-secrets for SOS.API (Development), or backend environment variables:
- `Ekyc:Provider`: Mock (default) or VNPT.
- `Vnpt:AccessToken`, `Vnpt:TokenId`, `Vnpt:TokenKey`: backend credentials, never client configuration.
- Optional tenant configuration: `Vnpt:MacAddress`, `Vnpt:BaseUrl` and individual path options.
- `Ekyc:AttemptsPerDay`: default 3; `Ekyc:CooldownSeconds`: default 60.

Restart backend after changing configuration. Access-token expiration requires replacing the token using the documented tenant procedure; no refresh endpoint is invented. Public key CA is not sent.

Reference adapter paths are experimental, from F:/Do_An/vnpt-ekyc-fullstack/docs/VNPT-CONTRACT.md and its tests. Upload file-service/addFile; OCR ai/v1/ocr/id; card ai/v1/card/liveness; face ai/v1/face/liveness; compare ai/v1/face/compare. Bearer token is Authorization header only; JSON token/client_session are opaque session identifiers. Redirects and HTTP request logging are disabled for this provider.

## API / clients
GET /api/ekyc/configuration
GET /api/ekyc/sessions/latest
GET /api/ekyc/sessions/{id}
POST /api/ekyc/sessions (clientRequestId, consent, consentVersion, expectedProvider)
POST /api/ekyc/sessions/{id}/images (frontImage, backImage, selfieImage)

Response includes processingState, checkOutcome, decisionState, isVerified and sanitized steps. There is no review API. Web and Flutter use the existing project theme. Flutter privacy details are expandable; Mock alone allows gallery demo photos with an explicit non-live warning. Verified state is derived from the backend, never from a face-match badge.

## Data handling and limits
No original photos, raw OCR or biometric templates are stored by the application. Photos are held in a bounded in-memory job queue and explicit buffers are cleared after processing. Multipart memory threshold avoids normal disk spooling. Mobile camera temp files are deleted after reading; provider-side retention still depends on the VNPT agreement. These are photo checks, not challenge SDK liveness or NFC/C06 verification.

Capture sessions expire after 10 minutes; processing lease is 7 minutes and each job has a 3-minute budget. Restart can lose in-memory jobs; polling expires the lease and the user must capture a new attempt. Queue saturation/timeouts/auth/quota errors use safe codes. Account activity and request limits are checked server-side. No real identity image is included in tests.

## Verification
Run backend adapter/service/controller tests with mocked HTTP and no test DB connection, Flutter eKYC provider/widget tests, targeted analyze and Web eKYC/layout tests. Actual VNPT acceptance and tenant business-code mapping still require user-controlled testing; no production verification claim is made from mocks.

## VNPT envelope parsing
`message=IDG-00000000` is recognized as an envelope only; upload still requires a hash, steps still require known verdicts, and explicit business errors (including nested ok=false/error_code) override it. Other IDG codes remain unrecognized. Safe warning logs include only operation category, HTTP status and exact allowlisted IDG code, never the response body. Support references are shown on clients. Recognizing an envelope alone never approves an identity; the automatic decision still requires all configured successful checks.
