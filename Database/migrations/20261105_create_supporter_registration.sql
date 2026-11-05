-- Prepared for manual execution only. Do not run automatically at application startup.
-- One app_user can submit multiple applications; at most one can be pending.
-- This script does not promote accounts or change supporter points.
BEGIN;
SET LOCAL lock_timeout = '5s';

CREATE TABLE IF NOT EXISTS public.supporter_registration (
    registration_id uuid PRIMARY KEY DEFAULT uuidv7(),
    app_user_id uuid NOT NULL,
    status varchar(30) NOT NULL DEFAULT 'pending',
    reason text,
    submitted_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    reviewed_at timestamptz,
    reviewed_by_staff_id uuid,
    rejection_reason text,

    CONSTRAINT fk_supporter_registration_user
        FOREIGN KEY (app_user_id) REFERENCES public.app_user(app_user_id) ON DELETE RESTRICT,
    CONSTRAINT fk_supporter_registration_reviewer
        FOREIGN KEY (reviewed_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE RESTRICT,
    CONSTRAINT ck_supporter_registration_status
        CHECK (status IN ('pending', 'approved', 'rejected')),
    CONSTRAINT ck_supporter_registration_reason
        CHECK (reason IS NULL OR char_length(btrim(reason)) BETWEEN 1 AND 1000),
    CONSTRAINT ck_supporter_registration_review
        CHECK (
            (status = 'pending' AND reviewed_at IS NULL AND reviewed_by_staff_id IS NULL AND rejection_reason IS NULL)
            OR
            (status = 'approved' AND reviewed_at IS NOT NULL AND reviewed_by_staff_id IS NOT NULL AND rejection_reason IS NULL)
            OR
            (status = 'rejected' AND reviewed_at IS NOT NULL AND reviewed_by_staff_id IS NOT NULL
                AND rejection_reason IS NOT NULL AND char_length(btrim(rejection_reason)) BETWEEN 1 AND 1000)
        ),
    CONSTRAINT ck_supporter_registration_review_time
        CHECK (reviewed_at IS NULL OR reviewed_at >= submitted_at)
);

-- Enforce the pending limit even when two requests arrive concurrently.
CREATE UNIQUE INDEX IF NOT EXISTS ux_supporter_registration_pending_user
    ON public.supporter_registration (app_user_id)
    WHERE status = 'pending';

CREATE INDEX IF NOT EXISTS ix_supporter_registration_user_submitted
    ON public.supporter_registration (app_user_id, submitted_at DESC, registration_id DESC);

CREATE INDEX IF NOT EXISTS ix_supporter_registration_status_submitted
    ON public.supporter_registration (status, submitted_at, registration_id);

COMMENT ON TABLE public.supporter_registration IS
    'Supporter application history. Role promotion and approval must be performed in one application transaction.';
COMMENT ON COLUMN public.supporter_registration.reason IS
    'Optional application motivation, up to 1000 trimmed characters. No identity images or biometric data.';
COMMENT ON COLUMN public.supporter_registration.reviewed_by_staff_id IS
    'Staff who approved/rejected the application. Authorization is enforced by the application, not by this FK.';

COMMIT;

-- Read-only verification after successful execution.
SELECT column_name, data_type, is_nullable, column_default
FROM information_schema.columns
WHERE table_schema = 'public' AND table_name = 'supporter_registration'
ORDER BY ordinal_position;

SELECT indexname, indexdef
FROM pg_indexes
WHERE schemaname = 'public' AND tablename = 'supporter_registration'
ORDER BY indexname;
