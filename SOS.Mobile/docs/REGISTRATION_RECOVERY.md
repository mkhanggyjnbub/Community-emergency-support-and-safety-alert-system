# Registration recovery

Only Mobile local persistence changes; no backend or database migration.
Login shows Continue email verification when a saved registration exists.
The optional RegistrationRecoveryRepository capability leaves demo/offline auth repositories unchanged.

One secure-storage JSON entry contains email, challengeId and expiresAt only.
No password, OTP, access/refresh token or authenticated session is created by this feature.
The current backend challenge response contains no expiry; the local 5-minute estimate and
60-second resend cooldown mirror its current policy. Backend validation is authoritative.
Expired OTP metadata is retained for up to 24 hours after expiry so a new code can be requested.
Opening recovery does not automatically resend mail. A successful resend renews local expiry.
Older/corrupt records are removed. Verification success, explicit cancellation, or a successful
new registration for another email clears/replaces the local record. Cancellation does not delete
the backend pending account. Back navigation keeps recovery available.

Storage failure preserves the in-memory challenge and shows a warning to finish verification
without closing the app; recovery cannot be promised if secure-storage writes fail.
Backend-invalid/replaced challenges still require starting registration again. No OTP submission
or resend is queued offline and no login/verified state is inferred from saved metadata.

Manual checks:
- Register, terminate the app, reopen Login, continue, then verify the email.
- Resume after five minutes: verification disabled, explicit resend available after cooldown.
- Resend then terminate/reopen: latest challenge is used, cooldown is preserved.
- Wrong OTP/network failure keeps recovery. Success removes it without signing in automatically.
- Cancel verification / Use another email removes the local record.
- Start registration for a second email: first email's challenge cannot be submitted for it.
