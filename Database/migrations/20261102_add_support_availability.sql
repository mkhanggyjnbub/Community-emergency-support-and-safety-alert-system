-- Allow an active Supporter to explicitly opt in or out of receiving
-- community SOS requests. Existing accounts remain opted out until enabled.
BEGIN;

ALTER TABLE app_user
    ADD COLUMN IF NOT EXISTS is_available_for_support boolean NOT NULL DEFAULT false;

ALTER TABLE app_user
    ADD COLUMN IF NOT EXISTS support_location geometry(Point, 4326),
    ADD COLUMN IF NOT EXISTS support_location_captured_at timestamptz;

ALTER TABLE app_user
    DROP CONSTRAINT IF EXISTS ck_app_user_support_availability;

ALTER TABLE app_user
    ADD CONSTRAINT ck_app_user_support_availability
    CHECK (user_type = 'Supporter' OR is_available_for_support = false);

CREATE INDEX IF NOT EXISTS ix_app_user_available_support_location
    ON app_user USING gist (support_location)
    WHERE is_available_for_support = true AND support_location IS NOT NULL;

COMMIT;
