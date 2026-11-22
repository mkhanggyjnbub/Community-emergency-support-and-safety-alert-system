BEGIN;

ALTER TABLE credibility_restriction_rule
    ADD COLUMN IF NOT EXISTS access_type varchar(20),
    ADD COLUMN IF NOT EXISTS max_usage integer,
    ADD COLUMN IF NOT EXISTS window_minutes integer,
    ADD COLUMN IF NOT EXISTS effective_from timestamptz,
    ADD COLUMN IF NOT EXISTS created_at timestamptz,
    ADD COLUMN IF NOT EXISTS version integer;

UPDATE credibility_restriction_rule
SET access_type = COALESCE(access_type, 'ALLOW'),
    effective_from = COALESCE(effective_from, updated_at, clock_timestamp()),
    created_at = COALESCE(created_at, updated_at, clock_timestamp()),
    version = COALESCE(version, 1)
WHERE access_type IS NULL OR effective_from IS NULL OR created_at IS NULL OR version IS NULL;

ALTER TABLE credibility_restriction_rule
    ALTER COLUMN access_type SET NOT NULL,
    ALTER COLUMN access_type SET DEFAULT 'ALLOW',
    ALTER COLUMN effective_from SET NOT NULL,
    ALTER COLUMN effective_from SET DEFAULT clock_timestamp(),
    ALTER COLUMN created_at SET NOT NULL,
    ALTER COLUMN created_at SET DEFAULT clock_timestamp(),
    ALTER COLUMN version SET NOT NULL,
    ALTER COLUMN version SET DEFAULT 1;

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_restriction_score_range') THEN
        ALTER TABLE credibility_restriction_rule ADD CONSTRAINT ck_restriction_score_range
            CHECK (min_score BETWEEN 0 AND 100 AND max_score BETWEEN 0 AND 100 AND min_score <= max_score);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_restriction_access_type') THEN
        ALTER TABLE credibility_restriction_rule ADD CONSTRAINT ck_restriction_access_type
            CHECK (access_type IN ('ALLOW', 'LIMIT', 'REVIEW', 'LIMIT_REVIEW', 'BLOCK'));
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_restriction_quota') THEN
        ALTER TABLE credibility_restriction_rule ADD CONSTRAINT ck_restriction_quota CHECK (
            (access_type IN ('LIMIT', 'LIMIT_REVIEW') AND max_usage > 0 AND window_minutes > 0)
            OR (access_type NOT IN ('LIMIT', 'LIMIT_REVIEW') AND max_usage IS NULL AND window_minutes IS NULL));
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_restriction_version') THEN
        ALTER TABLE credibility_restriction_rule ADD CONSTRAINT ck_restriction_version CHECK (version > 0);
    END IF;
END $$;

CREATE UNIQUE INDEX IF NOT EXISTS uq_credibility_restriction_rule_scope
    ON credibility_restriction_rule(action_code, min_score, max_score);
CREATE INDEX IF NOT EXISTS ix_credibility_restriction_effective
    ON credibility_restriction_rule(action_code, is_active, effective_from);

CREATE TABLE IF NOT EXISTS feature_usage_event (
    usage_event_id uuid PRIMARY KEY DEFAULT uuidv7(),
    user_id uuid NOT NULL,
    feature_code varchar(100) NOT NULL,
    request_id varchar(200) NOT NULL,
    status varchar(20) NOT NULL DEFAULT 'reserved',
    occurred_at timestamptz,
    reservation_expires_at timestamptz NOT NULL,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT fk_feature_usage_user FOREIGN KEY (user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE,
    CONSTRAINT ck_feature_usage_status CHECK (status IN ('reserved', 'completed')),
    CONSTRAINT ck_feature_usage_completion CHECK (
        (status = 'completed' AND occurred_at IS NOT NULL) OR (status = 'reserved' AND occurred_at IS NULL)),
    CONSTRAINT uq_feature_usage_request UNIQUE (user_id, feature_code, request_id)
);
CREATE INDEX IF NOT EXISTS ix_feature_usage_sliding_window
    ON feature_usage_event(user_id, feature_code, occurred_at);
CREATE INDEX IF NOT EXISTS ix_feature_usage_cleanup
    ON feature_usage_event(status, reservation_expires_at, occurred_at);

CREATE TABLE IF NOT EXISTS credibility_restriction_rule_history (
    history_id uuid PRIMARY KEY DEFAULT uuidv7(),
    restriction_rule_id uuid NOT NULL,
    updated_by_staff_id uuid NOT NULL,
    previous_version integer NOT NULL,
    new_version integer NOT NULL,
    old_values jsonb NOT NULL,
    new_values jsonb NOT NULL,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    notification_id uuid NOT NULL,
    CONSTRAINT fk_restriction_history_rule FOREIGN KEY (restriction_rule_id)
        REFERENCES credibility_restriction_rule(restriction_rule_id) ON DELETE RESTRICT,
    CONSTRAINT fk_restriction_history_staff FOREIGN KEY (updated_by_staff_id)
        REFERENCES staff(staff_id) ON DELETE RESTRICT,
    CONSTRAINT fk_restriction_history_notification FOREIGN KEY (notification_id)
        REFERENCES notification(notification_id) ON DELETE RESTRICT,
    CONSTRAINT uq_credibility_restriction_history_version UNIQUE (restriction_rule_id, new_version)
);

WITH administrator AS (
    SELECT staff_id FROM staff
    WHERE status = 'active' AND position = 'Administrator'
    ORDER BY created_at, staff_id
    LIMIT 1
), seed(feature_code, level_name, min_score, max_score, access_type, max_usage, window_minutes, description) AS (
    VALUES
      ('COMMENT_CREATE','Good',80,89,'LIMIT',20,1440,'Good users may create twenty comments per rolling 24 hours.'),
      ('CHECKPOINT_CREATE','Good',80,89,'LIMIT_REVIEW',5,1440,'Good checkpoint submissions require review and are limited to five per rolling 24 hours.'),
      ('CHECKPOINT_UPDATE','Good',80,89,'REVIEW',NULL,NULL,'Good checkpoint updates require review.'),
      ('CHECKPOINT_DELETE','Good',80,89,'REVIEW',NULL,NULL,'Good checkpoint deletions require review.'),
      ('DANGEROUS_ROUTE_CREATE','Good',80,89,'LIMIT_REVIEW',3,1440,'Good dangerous-route submissions require review and are limited to three per rolling 24 hours.'),
      ('DANGEROUS_ROUTE_UPDATE','Good',80,89,'REVIEW',NULL,NULL,'Good dangerous-route updates require review.'),
      ('DANGEROUS_ROUTE_DELETE','Good',80,89,'REVIEW',NULL,NULL,'Good dangerous-route deletions require review.'),
      ('REPORT_CREATE','Good',80,89,'LIMIT',10,1440,'Good users may submit ten reports per rolling 24 hours.'),
      ('COMMENT_CREATE','Warning',50,79,'LIMIT',10,1440,'Warning users may create ten comments per rolling 24 hours.'),
      ('CHECKPOINT_CREATE','Warning',50,79,'LIMIT_REVIEW',3,1440,'Warning checkpoint submissions require review and are limited to three per rolling 24 hours.'),
      ('CHECKPOINT_UPDATE','Warning',50,79,'REVIEW',NULL,NULL,'Warning checkpoint updates require review.'),
      ('CHECKPOINT_DELETE','Warning',50,79,'REVIEW',NULL,NULL,'Warning checkpoint deletions require review.'),
      ('DANGEROUS_ROUTE_CREATE','Warning',50,79,'LIMIT_REVIEW',2,1440,'Warning dangerous-route submissions require review and are limited to two per rolling 24 hours.'),
      ('DANGEROUS_ROUTE_UPDATE','Warning',50,79,'REVIEW',NULL,NULL,'Warning dangerous-route updates require review.'),
      ('DANGEROUS_ROUTE_DELETE','Warning',50,79,'REVIEW',NULL,NULL,'Warning dangerous-route deletions require review.'),
      ('REPORT_CREATE','Warning',50,79,'LIMIT_REVIEW',5,1440,'Warning reports require review and are limited to five per rolling 24 hours.'),
      ('COMMENT_CREATE','Restricted',20,49,'LIMIT',5,1440,'Restricted users may create five comments per rolling 24 hours.'),
      ('COMMENT_UPDATE','Restricted',20,49,'REVIEW',NULL,NULL,'Restricted comment updates require review.'),
      ('CHECKPOINT_CREATE','Restricted',20,49,'LIMIT_REVIEW',2,1440,'Restricted checkpoint submissions require review and are limited to two per rolling 24 hours.'),
      ('CHECKPOINT_UPDATE','Restricted',20,49,'REVIEW',NULL,NULL,'Restricted checkpoint updates require review.'),
      ('CHECKPOINT_DELETE','Restricted',20,49,'REVIEW',NULL,NULL,'Restricted checkpoint deletions require review.'),
      ('DANGEROUS_ROUTE_CREATE','Restricted',20,49,'LIMIT_REVIEW',1,1440,'Restricted dangerous-route submissions require review and are limited to one per rolling 24 hours.'),
      ('DANGEROUS_ROUTE_UPDATE','Restricted',20,49,'REVIEW',NULL,NULL,'Restricted dangerous-route updates require review.'),
      ('DANGEROUS_ROUTE_DELETE','Restricted',20,49,'REVIEW',NULL,NULL,'Restricted dangerous-route deletions require review.'),
      ('REPORT_CREATE','Restricted',20,49,'LIMIT_REVIEW',3,1440,'Restricted reports require review and are limited to three per rolling 24 hours.'),
      ('SUPPORTER_REGISTER','Restricted',20,49,'BLOCK',NULL,NULL,'Restricted users cannot register as Supporters.'),
      ('SUPPORTER_READY','Restricted',20,49,'BLOCK',NULL,NULL,'Restricted Supporters cannot turn on Ready status.'),
      ('RESCUE_ACCEPT','Restricted',20,49,'BLOCK',NULL,NULL,'Restricted Supporters cannot accept a new rescue.'),
      ('COMMENT_CREATE','Critical',0,19,'BLOCK',NULL,NULL,'Critical users cannot create comments.'),
      ('COMMENT_UPDATE','Critical',0,19,'BLOCK',NULL,NULL,'Critical users cannot edit comments.'),
      ('CHECKPOINT_CREATE','Critical',0,19,'BLOCK',NULL,NULL,'Critical users cannot create checkpoints directly.'),
      ('CHECKPOINT_UPDATE','Critical',0,19,'BLOCK',NULL,NULL,'Critical users cannot update checkpoints directly.'),
      ('CHECKPOINT_DELETE','Critical',0,19,'BLOCK',NULL,NULL,'Critical users cannot delete checkpoints directly.'),
      ('DANGEROUS_ROUTE_CREATE','Critical',0,19,'BLOCK',NULL,NULL,'Critical users cannot create dangerous routes directly.'),
      ('DANGEROUS_ROUTE_UPDATE','Critical',0,19,'BLOCK',NULL,NULL,'Critical users cannot update dangerous routes directly.'),
      ('DANGEROUS_ROUTE_DELETE','Critical',0,19,'BLOCK',NULL,NULL,'Critical users cannot delete dangerous routes directly.'),
      ('REPORT_CREATE','Critical',0,19,'LIMIT_REVIEW',2,1440,'Critical reports require review and are limited to two per rolling 24 hours.'),
      ('SUPPORTER_REGISTER','Critical',0,19,'BLOCK',NULL,NULL,'Critical users cannot register as Supporters.'),
      ('SUPPORTER_READY','Critical',0,19,'BLOCK',NULL,NULL,'Critical Supporters cannot turn on Ready status.'),
      ('RESCUE_ACCEPT','Critical',0,19,'BLOCK',NULL,NULL,'Critical Supporters cannot accept a new rescue.')
)
INSERT INTO credibility_restriction_rule(
    restriction_rule_id, restriction_name, min_score, max_score, action_code, access_type,
    max_usage, window_minutes, description, is_active, effective_from, created_at,
    updated_by_staff_id, updated_at, version)
SELECT uuidv7(), seed.feature_code || ' - ' || seed.level_name, seed.min_score, seed.max_score,
       seed.feature_code, seed.access_type, seed.max_usage, seed.window_minutes, seed.description,
       true, clock_timestamp(), clock_timestamp(), administrator.staff_id, clock_timestamp(), 1
FROM seed CROSS JOIN administrator
ON CONFLICT (action_code, min_score, max_score) DO UPDATE SET
    restriction_name = EXCLUDED.restriction_name,
    access_type = EXCLUDED.access_type,
    max_usage = EXCLUDED.max_usage,
    window_minutes = EXCLUDED.window_minutes,
    description = EXCLUDED.description,
    is_active = true,
    effective_from = clock_timestamp(),
    updated_by_staff_id = EXCLUDED.updated_by_staff_id,
    updated_at = clock_timestamp(),
    version = credibility_restriction_rule.version + 1;

COMMIT;
