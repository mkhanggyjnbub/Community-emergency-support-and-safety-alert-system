BEGIN;

ALTER TABLE rescue_request
    DROP CONSTRAINT IF EXISTS rescue_request_status_check;

ALTER TABLE rescue_request
    ADD CONSTRAINT rescue_request_status_check
    CHECK (status IN (
        'pending', 'accepted', 'en_route', 'arrived',
        'pending_review', 'completed', 'rejected', 'declined', 'cancelled'
    ));

ALTER TABLE rescue_request
    ADD COLUMN IF NOT EXISTS completion_image_url varchar(2048),
    ADD COLUMN IF NOT EXISTS completion_submitted_at timestamptz,
    ADD COLUMN IF NOT EXISTS reviewed_at timestamptz,
    ADD COLUMN IF NOT EXISTS review_note text;

ALTER TABLE rescue_request
    ADD CONSTRAINT ck_rescue_completion_submission
    CHECK (
        status NOT IN ('pending_review', 'rejected')
        OR (completion_image_url IS NOT NULL AND completion_submitted_at IS NOT NULL)
    ),
    ADD CONSTRAINT ck_rescue_completion_review
    CHECK (
        (status = 'pending_review' AND reviewed_at IS NULL)
        OR status <> 'pending_review'
    );

CREATE INDEX IF NOT EXISTS ix_rescue_pending_review_submitted
    ON rescue_request (completion_submitted_at, rescue_request_id)
    WHERE status = 'pending_review';

DROP INDEX IF EXISTS ux_open_rescue_assignment;
CREATE UNIQUE INDEX ux_open_rescue_assignment
    ON rescue_request (sos_request_id, supporter_user_id)
    WHERE status IN ('pending', 'accepted', 'en_route', 'arrived', 'pending_review');

COMMIT;
