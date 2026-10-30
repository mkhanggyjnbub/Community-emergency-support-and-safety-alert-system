# Registration email delivery

Registration and resend commit a pending account/verification challenge before
attempting email delivery. Delivery failure must not activate the account.
They return HTTP 503 with a safe message and `Retry-After: 60` if SMTP delivery
fails. HTTP 429 separately indicates a registration/resend cooldown or API rate
limit. The Web form displays the remaining cooldown and does not retry itself.
Registration/resend cooldown uses the persisted challenge under the registration
transaction lock. Rejected validation/conflict/cooldown requests do not start a
second in-memory send window. The API's per-IP request limiter remains separate.

Configure SMTP locally in `Backend/SOS.API` using .NET User Secrets or environment
variables. Required settings are `Smtp:Host`, `Smtp:Port`, `Smtp:EnableSsl`,
`Smtp:Username`, and `Smtp:Password`; `Smtp:SenderName` is optional.

```powershell
cd Backend/SOS.API
dotnet user-secrets set "Smtp:Username" "YOUR_SENDER_EMAIL"
dotnet user-secrets set "Smtp:Password" "YOUR_SMTP_APP_PASSWORD"
```

Use the SMTP provider's required credentials (an app password where applicable),
not a Google OAuth client ID/secret. Do not commit credentials or paste them into
chat/logs. Restart SOS.API after changing its configuration. Also configure the
provider's host, port and TLS mode if they differ from the shared settings.

A delivery error can leave a pending account. After correcting SMTP and waiting
for the cooldown, submit registration again or resend using the existing challenge;
do not delete user data to work around delivery failures. Pending accounts remain
unverified until a valid OTP for the current challenge is consumed.

SMTP sends have a 10-second deadline by default (`Smtp:SendTimeoutSeconds`, range
1-120). Keep this below the client HTTP timeout, allowing time for database work
(Web currently waits 15 seconds). Async SMTP uses a linked cancellation token;
setting `SmtpClient.Timeout` alone does not bound `SendMailAsync`.
Logs record elapsed milliseconds for SMTP acceptance, failure or timeout without
logging the recipient, OTP or credentials. SMTP acceptance is not confirmation
that the message has reached the inbox; provider filtering/delivery may add delay.
Sending is awaited; no automatic retry or untracked background send is used.
