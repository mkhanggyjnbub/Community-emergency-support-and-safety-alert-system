ALTER TABLE dangerous_route
    ADD COLUMN IF NOT EXISTS expires_at timestamptz;

ALTER TABLE danger_zone
    ADD COLUMN IF NOT EXISTS expires_at timestamptz;

CREATE INDEX IF NOT EXISTS ix_route_active_expiry
    ON dangerous_route (expires_at)
    WHERE status = 'approved';

CREATE INDEX IF NOT EXISTS ix_zone_active_expiry
    ON danger_zone (expires_at)
    WHERE status = 'approved';
