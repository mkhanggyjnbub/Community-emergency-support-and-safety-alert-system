BEGIN;
SET LOCAL lock_timeout = '5s';

-- Normalize legacy balances before enforcing the bounded Support Point scale.
UPDATE public.supporter_performance
SET current_support_points = LEAST(100, GREATEST(0, current_support_points)),
    updated_at = clock_timestamp()
WHERE current_support_points NOT BETWEEN 0 AND 100;

ALTER TABLE public.supporter_performance
    ADD COLUMN IF NOT EXISTS lifecycle_data jsonb;

UPDATE public.supporter_performance
SET lifecycle_data = '{"version":1,"events":[],"summary":{}}'::jsonb
WHERE lifecycle_data IS NULL;

ALTER TABLE public.supporter_performance
    ALTER COLUMN lifecycle_data SET DEFAULT '{"version":1,"events":[],"summary":{}}'::jsonb,
    ALTER COLUMN lifecycle_data SET NOT NULL;

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_supporter_points_range') THEN
        ALTER TABLE public.supporter_performance
            ADD CONSTRAINT ck_supporter_points_range
            CHECK (current_support_points BETWEEN 0 AND 100);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_supporter_lifecycle_shape') THEN
        ALTER TABLE public.supporter_performance
            ADD CONSTRAINT ck_supporter_lifecycle_shape CHECK (
                jsonb_typeof(lifecycle_data) = 'object'
                AND jsonb_typeof(lifecycle_data -> 'events') = 'array'
                AND jsonb_typeof(lifecycle_data -> 'summary') = 'object'
            );
    END IF;
END $$;

-- Keep the historical event vocabulary aligned with every producer. Older
-- schema snapshots used an inline check with the generated constraint name.
ALTER TABLE public.support_point_history
    DROP CONSTRAINT IF EXISTS support_point_history_event_type_check;
ALTER TABLE public.support_point_history
    DROP CONSTRAINT IF EXISTS ck_support_history_event_type;
ALTER TABLE public.support_point_history
    DROP CONSTRAINT IF EXISTS ck_support_history_source;
ALTER TABLE public.support_point_history
    ADD CONSTRAINT ck_support_history_event_type CHECK (event_type IN (
        'account_initialization', 'manual_adjustment', 'rescue_reward',
        'violation_penalty', 'restoration', 'reinstatement_adjustment'
    ));
ALTER TABLE public.support_point_history
    ADD CONSTRAINT ck_support_history_source CHECK (
        (event_type = 'account_initialization'
            AND point_delta > 0
            AND performed_by_staff_id IS NULL
            AND rescue_request_id IS NULL
            AND violation_record_id IS NULL
            AND source_restore_request_id IS NULL)
        OR (event_type = 'manual_adjustment'
            AND point_delta <> 0
            AND performed_by_staff_id IS NOT NULL
            AND rescue_request_id IS NULL
            AND violation_record_id IS NULL
            AND source_restore_request_id IS NULL)
        OR (event_type = 'rescue_reward'
            AND point_delta > 0
            AND rescue_request_id IS NOT NULL
            AND violation_record_id IS NULL
            AND source_restore_request_id IS NULL)
        OR (event_type = 'violation_penalty'
            AND point_delta < 0
            AND performed_by_staff_id IS NOT NULL
            AND rescue_request_id IS NULL
            AND violation_record_id IS NOT NULL
            AND source_restore_request_id IS NULL)
        OR (event_type = 'restoration'
            AND point_delta > 0
            AND performed_by_staff_id IS NOT NULL
            AND rescue_request_id IS NULL
            AND violation_record_id IS NULL
            AND source_restore_request_id IS NOT NULL)
        OR (event_type = 'reinstatement_adjustment'
            AND point_delta <> 0
            AND performed_by_staff_id IS NOT NULL
            AND rescue_request_id IS NULL
            AND violation_record_id IS NULL
            AND source_restore_request_id IS NULL)
    ));

-- A demoted former Supporter remains a Customer while retaining lifecycle state.
ALTER TABLE public.app_user DROP CONSTRAINT IF EXISTS ck_app_user_supporter_status;
ALTER TABLE public.app_user DROP CONSTRAINT IF EXISTS app_user_supporter_status_check;
ALTER TABLE public.app_user
    ADD CONSTRAINT ck_app_user_supporter_status CHECK (
        (user_type = 'Supporter' AND supporter_status IN
            ('pending', 'active', 'probation', 'demotion_pending', 'suspended', 'inactive'))
        OR (user_type = 'Customer' AND (supporter_status IS NULL OR supporter_status = 'demoted'))
        OR (user_type NOT IN ('Customer', 'Supporter') AND supporter_status IS NULL)
    );

ALTER TABLE public.supporter_registration
    ADD COLUMN IF NOT EXISTS application_type varchar(30),
    ADD COLUMN IF NOT EXISTS demotion_event_id uuid,
    ADD COLUMN IF NOT EXISTS support_points_at_submission integer,
    ADD COLUMN IF NOT EXISTS credibility_score_at_submission integer,
    ADD COLUMN IF NOT EXISTS review_note text;

UPDATE public.supporter_registration
SET application_type = 'initial'
WHERE application_type IS NULL;

ALTER TABLE public.supporter_registration
    ALTER COLUMN application_type SET DEFAULT 'initial',
    ALTER COLUMN application_type SET NOT NULL;

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_supporter_registration_type') THEN
        ALTER TABLE public.supporter_registration
            ADD CONSTRAINT ck_supporter_registration_type
            CHECK (application_type IN ('initial', 'reinstatement'));
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_supporter_registration_demotion_event') THEN
        ALTER TABLE public.supporter_registration
            ADD CONSTRAINT ck_supporter_registration_demotion_event CHECK (
                (application_type = 'initial' AND demotion_event_id IS NULL)
                OR (application_type = 'reinstatement' AND demotion_event_id IS NOT NULL)
            );
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_supporter_registration_point_snapshots') THEN
        ALTER TABLE public.supporter_registration
            ADD CONSTRAINT ck_supporter_registration_point_snapshots CHECK (
                (support_points_at_submission IS NULL OR support_points_at_submission BETWEEN 0 AND 100)
                AND (credibility_score_at_submission IS NULL OR credibility_score_at_submission BETWEEN 0 AND 100)
            );
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_supporter_registration_review_note') THEN
        ALTER TABLE public.supporter_registration
            ADD CONSTRAINT ck_supporter_registration_review_note CHECK (
                review_note IS NULL OR char_length(btrim(review_note)) BETWEEN 1 AND 1000
            );
    END IF;
END $$;

CREATE INDEX IF NOT EXISTS ix_supporter_registration_type_status_submitted
    ON public.supporter_registration(application_type, status, submitted_at DESC);

-- Initial points are created by the Backend inside the same transaction that
-- promotes the account. Database triggers must not duplicate or reset them.
DROP TRIGGER IF EXISTS trg_initialize_supporter_points ON public.app_user;
DROP FUNCTION IF EXISTS public.initialize_supporter_points();

COMMIT;
