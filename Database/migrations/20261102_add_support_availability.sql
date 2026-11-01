-- Allow an active Supporter to explicitly opt in or out of receiving
-- community SOS requests. Existing accounts remain opted out until enabled.
BEGIN;

ALTER TABLE app_user
    ADD COLUMN IF NOT EXISTS is_available_for_support boolean NOT NULL DEFAULT false;

ALTER TABLE app_user
    DROP CONSTRAINT IF EXISTS ck_app_user_support_availability;

ALTER TABLE app_user
    ADD CONSTRAINT ck_app_user_support_availability
    CHECK (user_type = 'Supporter' OR is_available_for_support = false);

COMMIT;
