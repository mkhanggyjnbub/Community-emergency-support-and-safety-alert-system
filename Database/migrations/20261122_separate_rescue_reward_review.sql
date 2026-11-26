BEGIN;

ALTER TABLE rescue_request
    ADD COLUMN IF NOT EXISTS reward_review_status varchar(20);

ALTER TABLE rescue_request
    DROP CONSTRAINT IF EXISTS ck_rescue_completion_submission,
    DROP CONSTRAINT IF EXISTS ck_rescue_completion_review,
    DROP CONSTRAINT IF EXISTS rescue_request_reward_review_status_check;

UPDATE rescue_request
SET reward_review_status = CASE
        WHEN status = 'pending_review' THEN 'pending'
        WHEN status = 'rejected' THEN 'rejected'
        WHEN status = 'completed' AND reviewed_at IS NOT NULL AND completion_image_url IS NOT NULL THEN 'approved'
        WHEN status = 'completed' AND reviewed_at IS NULL AND completion_image_url IS NOT NULL THEN 'pending'
        ELSE reward_review_status
    END,
    status = CASE WHEN status IN ('pending_review', 'rejected') THEN 'completed' ELSE status END,
    completed_at = CASE
        WHEN status IN ('pending_review', 'rejected')
            THEN COALESCE(completed_at, reviewed_at, completion_submitted_at)
        ELSE completed_at
    END;

ALTER TABLE rescue_request
    ADD CONSTRAINT rescue_request_reward_review_status_check
        CHECK (reward_review_status IS NULL OR reward_review_status IN ('pending', 'approved', 'rejected')),
    ADD CONSTRAINT ck_rescue_completion_submission
        CHECK (
            reward_review_status IS NULL
            OR (completion_image_url IS NOT NULL AND completion_submitted_at IS NOT NULL)
        ),
    ADD CONSTRAINT ck_rescue_completion_review
        CHECK (
            (reward_review_status = 'pending' AND reviewed_at IS NULL)
            OR (reward_review_status IN ('approved', 'rejected') AND reviewed_at IS NOT NULL)
            OR reward_review_status IS NULL
        );

DROP INDEX IF EXISTS ix_rescue_pending_review_submitted;
CREATE INDEX ix_rescue_pending_review_submitted
    ON rescue_request (completion_submitted_at, rescue_request_id)
    WHERE reward_review_status = 'pending';

COMMIT;
