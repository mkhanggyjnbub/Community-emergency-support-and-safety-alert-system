BEGIN;

ALTER TABLE notification DROP CONSTRAINT IF EXISTS ck_notification_location_scope;
ALTER TABLE notification ADD CONSTRAINT ck_notification_location_scope CHECK (
    (recipient_scope = 'all' AND province_code IS NULL AND commune_code IS NULL) OR
    (recipient_scope = 'by_location' AND province_code ~ '^[0-9]{2}$'
        AND (commune_code IS NULL OR commune_code ~ '^[0-9]{5}$'))
);

COMMIT;
