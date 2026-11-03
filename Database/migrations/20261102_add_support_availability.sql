-- Allow an active Supporter to explicitly opt in or out of receiving
-- community SOS requests. Existing accounts remain opted out until enabled.
BEGIN;

ALTER TABLE app_user
    ADD COLUMN IF NOT EXISTS is_available_for_support boolean NOT NULL DEFAULT false;

ALTER TABLE app_user
    ADD COLUMN IF NOT EXISTS support_location geometry(Point, 4326),
    ADD COLUMN IF NOT EXISTS support_location_captured_at timestamptz,
    ADD COLUMN IF NOT EXISTS support_location_accuracy_m numeric(8,2);

ALTER TABLE app_user
    DROP CONSTRAINT IF EXISTS ck_app_user_support_availability;

ALTER TABLE app_user
    ADD CONSTRAINT ck_app_user_support_availability
    CHECK (user_type = 'Supporter' OR is_available_for_support = false);

ALTER TABLE app_user
    DROP CONSTRAINT IF EXISTS ck_app_user_support_location_accuracy;

ALTER TABLE app_user
    ADD CONSTRAINT ck_app_user_support_location_accuracy
    CHECK (support_location_accuracy_m IS NULL OR support_location_accuracy_m >= 0);

CREATE INDEX IF NOT EXISTS ix_app_user_available_support_location
    ON app_user USING gist (support_location)
    WHERE is_available_for_support = true AND support_location IS NOT NULL;

COMMIT;
