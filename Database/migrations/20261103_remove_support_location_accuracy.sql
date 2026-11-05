-- The supporter dispatch workflow only needs the latest location and the time
-- it was captured. Remove the unused GPS accuracy column from existing databases.
BEGIN;

ALTER TABLE app_user
    DROP CONSTRAINT IF EXISTS ck_app_user_support_location_accuracy;

ALTER TABLE app_user
    DROP COLUMN IF EXISTS support_location_accuracy_m;

COMMIT;
