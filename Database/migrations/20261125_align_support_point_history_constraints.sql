-- Backend is the single owner of initial Support Point creation. Align the
-- event vocabulary and source-shape constraint with every current producer.
BEGIN;
SET LOCAL lock_timeout = '5s';
SET LOCAL statement_timeout = '30s';

DROP TRIGGER IF EXISTS trg_initialize_supporter_points ON public.app_user;
DROP FUNCTION IF EXISTS public.initialize_supporter_points();

-- Normalize only legacy initialization events whose meaning is unambiguous.
UPDATE public.support_point_history
SET event_type = 'account_initialization'
WHERE event_type = 'initial_supporter_points'
  AND point_delta > 0
  AND rescue_request_id IS NULL
  AND violation_record_id IS NULL
  AND source_restore_request_id IS NULL;

UPDATE public.support_point_history
SET event_type = 'account_initialization'
WHERE event_type = 'adjustment'
  AND point_delta > 0
  AND idempotency_key LIKE 'supporter-initial:%'
  AND rescue_request_id IS NULL
  AND violation_record_id IS NULL
  AND source_restore_request_id IS NULL;

DO $$
DECLARE
    unsupported_types text;
    invalid_source_count bigint;
BEGIN
    SELECT string_agg(event_type, ', ' ORDER BY event_type)
    INTO unsupported_types
    FROM (
        SELECT DISTINCT event_type
        FROM public.support_point_history
        WHERE event_type NOT IN (
            'account_initialization',
            'manual_adjustment',
            'rescue_reward',
            'violation_penalty',
            'restoration',
            'reinstatement_adjustment'
        )
    ) unsupported;

    IF unsupported_types IS NOT NULL THEN
        RAISE EXCEPTION
            'Unsupported support_point_history event types require manual migration: %',
            unsupported_types;
    END IF;

    SELECT count(*)
    INTO invalid_source_count
    FROM public.support_point_history
    WHERE NOT (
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
    );

    IF invalid_source_count > 0 THEN
        RAISE EXCEPTION
            '% support_point_history rows have an invalid event/source shape',
            invalid_source_count;
    END IF;
END $$;

ALTER TABLE public.support_point_history
    DROP CONSTRAINT IF EXISTS support_point_history_event_type_check,
    DROP CONSTRAINT IF EXISTS ck_support_history_event_type,
    DROP CONSTRAINT IF EXISTS ck_support_history_source;

ALTER TABLE public.support_point_history
    ADD CONSTRAINT ck_support_history_event_type CHECK (event_type IN (
        'account_initialization',
        'manual_adjustment',
        'rescue_reward',
        'violation_penalty',
        'restoration',
        'reinstatement_adjustment'
    )) NOT VALID;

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
    ) NOT VALID;

ALTER TABLE public.support_point_history
    VALIDATE CONSTRAINT ck_support_history_event_type;
ALTER TABLE public.support_point_history
    VALIDATE CONSTRAINT ck_support_history_source;

DROP INDEX IF EXISTS public.ux_support_history_rescue_event;
CREATE UNIQUE INDEX ux_support_history_rescue_event
    ON public.support_point_history (rescue_request_id, event_type)
    WHERE event_type = 'rescue_reward';

COMMIT;
