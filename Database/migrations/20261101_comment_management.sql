BEGIN;

-- New valid comments are public immediately. Existing rows retain their current status.
ALTER TABLE comment ALTER COLUMN status SET DEFAULT 'published';

CREATE INDEX IF NOT EXISTS ix_comment_checkpoint_published
    ON comment (checkpoint_id, status, created_at DESC)
    WHERE checkpoint_id IS NOT NULL AND status = 'published';

CREATE INDEX IF NOT EXISTS ix_comment_route_published
    ON comment (route_id, status, created_at DESC)
    WHERE route_id IS NOT NULL AND status = 'published';

CREATE INDEX IF NOT EXISTS ix_comment_zone_published
    ON comment (zone_id, status, created_at DESC)
    WHERE zone_id IS NOT NULL AND status = 'published';

CREATE INDEX IF NOT EXISTS ix_report_comment_status
    ON report (comment_id, status, reporter_user_id)
    WHERE comment_id IS NOT NULL;

COMMIT;
