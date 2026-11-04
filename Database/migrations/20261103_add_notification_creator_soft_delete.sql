BEGIN;

ALTER TABLE notification
    ADD COLUMN IF NOT EXISTS is_hidden_by_creator boolean NOT NULL DEFAULT false;

CREATE INDEX IF NOT EXISTS ix_notification_created_visible
    ON notification (created_by_staff_id, created_at DESC)
    WHERE created_by_staff_id IS NOT NULL AND is_hidden_by_creator = false;

COMMIT;
