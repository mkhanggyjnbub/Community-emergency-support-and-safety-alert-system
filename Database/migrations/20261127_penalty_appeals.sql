BEGIN;

ALTER TABLE app_user
    ADD COLUMN IF NOT EXISTS suspended_from timestamptz;

ALTER TABLE violation_record
    ADD COLUMN IF NOT EXISTS supporter_suspension_until timestamptz,
    ADD COLUMN IF NOT EXISTS appeal_deadline timestamptz,
    ADD COLUMN IF NOT EXISTS account_suspension_from timestamptz,
    ADD COLUMN IF NOT EXISTS appeal_reason text,
    ADD COLUMN IF NOT EXISTS appeal_submitted_at timestamptz,
    ADD COLUMN IF NOT EXISTS appeal_decision varchar(12),
    ADD COLUMN IF NOT EXISTS appeal_review_note text,
    ADD COLUMN IF NOT EXISTS appeal_reviewed_at timestamptz,
    ADD COLUMN IF NOT EXISTS appeal_reviewed_by_staff_id uuid REFERENCES staff(staff_id);

CREATE INDEX IF NOT EXISTS ix_violation_appeal_owner
    ON violation_record(user_id, created_at DESC) WHERE appeal_deadline IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_violation_appeal_submitted_at
    ON violation_record(appeal_submitted_at DESC) WHERE appeal_submitted_at IS NOT NULL;

COMMIT;
