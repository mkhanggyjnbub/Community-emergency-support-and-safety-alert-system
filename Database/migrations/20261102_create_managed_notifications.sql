BEGIN;

ALTER TABLE app_user
    ADD COLUMN IF NOT EXISTS province_code varchar(2),
    ADD COLUMN IF NOT EXISTS commune_code varchar(5);

ALTER TABLE app_user DROP CONSTRAINT IF EXISTS ck_app_user_address_codes;
ALTER TABLE app_user ADD CONSTRAINT ck_app_user_address_codes CHECK (
    (province_code IS NULL AND commune_code IS NULL) OR
    (province_code ~ '^[0-9]{2}$' AND commune_code ~ '^[0-9]{5}$')
);
CREATE INDEX IF NOT EXISTS ix_app_user_address_codes
    ON app_user (province_code, commune_code, user_type, status);

ALTER TABLE login_device
    ADD COLUMN IF NOT EXISTS push_token varchar(4096),
    ADD COLUMN IF NOT EXISTS push_token_updated_at timestamptz;
CREATE INDEX IF NOT EXISTS ix_login_device_active_push
    ON login_device (app_user_id)
    WHERE push_token IS NOT NULL AND revoked_at IS NULL;

ALTER TABLE notification
    ADD COLUMN IF NOT EXISTS lifecycle_status varchar(20) NOT NULL DEFAULT 'sent',
    ADD COLUMN IF NOT EXISTS target_audiences text[] NOT NULL DEFAULT ARRAY[]::text[],
    ADD COLUMN IF NOT EXISTS recipient_scope varchar(20) NOT NULL DEFAULT 'all',
    ADD COLUMN IF NOT EXISTS province_code varchar(2),
    ADD COLUMN IF NOT EXISTS commune_code varchar(5),
    ADD COLUMN IF NOT EXISTS scheduled_at timestamptz,
    ADD COLUMN IF NOT EXISTS processing_started_at timestamptz,
    ADD COLUMN IF NOT EXISTS sent_at timestamptz,
    ADD COLUMN IF NOT EXISTS failed_at timestamptz,
    ADD COLUMN IF NOT EXISTS failure_reason varchar(1000),
    ADD COLUMN IF NOT EXISTS delivery_attempts integer NOT NULL DEFAULT 0;

UPDATE notification
SET sent_at = COALESCE(sent_at, created_at)
WHERE lifecycle_status = 'sent' AND sent_at IS NULL;

ALTER TABLE notification DROP CONSTRAINT IF EXISTS ck_notification_lifecycle_status;
ALTER TABLE notification ADD CONSTRAINT ck_notification_lifecycle_status
    CHECK (lifecycle_status IN ('scheduled', 'processing', 'sent', 'failed'));
ALTER TABLE notification DROP CONSTRAINT IF EXISTS ck_notification_recipient_scope;
ALTER TABLE notification ADD CONSTRAINT ck_notification_recipient_scope
    CHECK (recipient_scope IN ('all', 'by_location'));
ALTER TABLE notification DROP CONSTRAINT IF EXISTS ck_notification_location_scope;
ALTER TABLE notification ADD CONSTRAINT ck_notification_location_scope CHECK (
    (recipient_scope = 'all' AND province_code IS NULL AND commune_code IS NULL) OR
    (recipient_scope = 'by_location' AND province_code ~ '^[0-9]{2}$'
        AND (commune_code IS NULL OR commune_code ~ '^[0-9]{5}$'))
);
ALTER TABLE notification DROP CONSTRAINT IF EXISTS ck_notification_schedule;
ALTER TABLE notification ADD CONSTRAINT ck_notification_schedule CHECK (
    (lifecycle_status <> 'scheduled') OR scheduled_at IS NOT NULL
);
ALTER TABLE notification DROP CONSTRAINT IF EXISTS ck_notification_attempts;
ALTER TABLE notification ADD CONSTRAINT ck_notification_attempts CHECK (delivery_attempts >= 0);
CREATE INDEX IF NOT EXISTS ix_notification_scheduled_due
    ON notification (lifecycle_status, scheduled_at)
    WHERE lifecycle_status = 'scheduled';
CREATE INDEX IF NOT EXISTS ix_notification_created_by_staff
    ON notification (created_by_staff_id, created_at DESC)
    WHERE created_by_staff_id IS NOT NULL;

ALTER TABLE notification_recipient
    ADD COLUMN IF NOT EXISTS last_error varchar(1000);
ALTER TABLE notification_recipient
    DROP CONSTRAINT IF EXISTS notification_recipient_delivery_status_check;
ALTER TABLE notification_recipient ADD CONSTRAINT notification_recipient_delivery_status_check
    CHECK (delivery_status IN ('pending', 'delivered', 'dispatched', 'failed'));

COMMIT;
