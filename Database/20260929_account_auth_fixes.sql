BEGIN;

ALTER TABLE auth_token
    DROP CONSTRAINT IF EXISTS auth_token_purpose_check;

ALTER TABLE auth_token
    ADD CONSTRAINT auth_token_purpose_check
    CHECK (purpose IN (
        'access_token',
        'email_verification',
        'password_reset',
        'evidence_recovery',
        'otp'
    ));

COMMIT;
