-- Target: the current Neon schema after the Supporter Lifecycle and rescue review migrations.
-- Run first on a Neon branch. See the companion runbook for prerequisites and rollback.
BEGIN;
SET LOCAL lock_timeout = '5s';

-- Freeze the data inspected by the preflight until the new checks are validated.
LOCK TABLE public.app_user, public.supporter_performance IN SHARE ROW EXCLUSIVE MODE;
LOCK TABLE public.support_point_history IN ACCESS EXCLUSIVE MODE;

SELECT conrelid::regclass AS table_name, conname, convalidated, pg_get_constraintdef(oid) AS definition
FROM pg_constraint
WHERE conrelid IN ('public.support_point_history'::regclass, 'public.supporter_performance'::regclass)
   OR confrelid = 'public.support_point_history'::regclass
ORDER BY table_name, conname;

SELECT indexname, indexdef
FROM pg_indexes
WHERE schemaname = 'public' AND tablename = 'support_point_history'
ORDER BY indexname;

SELECT t.tgname, t.tgenabled, pg_get_triggerdef(t.oid), pg_get_functiondef(t.tgfoid)
FROM pg_trigger AS t
WHERE t.tgrelid = 'public.app_user'::regclass AND t.tgname = 'trg_initialize_supporter_points';

SELECT event_type, count(*) AS entries, min(point_delta) AS min_delta, max(point_delta) AS max_delta,
       count(*) FILTER (WHERE balance_after NOT BETWEEN 0 AND 100) AS out_of_range_balances,
       count(rescue_request_id) AS with_rescue,
       count(violation_record_id) AS with_violation,
       count(source_restore_request_id) AS with_restore,
       count(performed_by_staff_id) AS with_staff
FROM public.support_point_history
GROUP BY event_type
ORDER BY event_type;

SELECT count(*) FILTER (WHERE p.current_support_points NOT BETWEEN 0 AND 100) AS out_of_range_balances,
       count(*) FILTER (WHERE u.user_type = 'Supporter' AND p.supporter_user_id IS NULL) AS supporters_without_performance
FROM public.app_user AS u
LEFT JOIN public.supporter_performance AS p ON p.supporter_user_id = u.app_user_id;

-- Keep historical spellings. A failed validation rolls back the DDL and leaves
-- unexpected rows for operator review, with no inferred conversion or balance update.
ALTER TABLE public.support_point_history
    DROP CONSTRAINT IF EXISTS support_point_history_event_type_check,
    DROP CONSTRAINT IF EXISTS ck_support_history_event_type,
    DROP CONSTRAINT IF EXISTS ck_support_history_source,
    ADD CONSTRAINT ck_support_history_event_type CHECK (event_type IN (
        'initial_supporter_points', 'rescue_reward', 'violation_penalty',
        'restoration', 'manual_adjustment', 'reinstatement_adjustment',
        'penalty', 'adjustment', 'account_initialization', 'performance_bonus', 'correction'
    )) NOT VALID,
    ADD CONSTRAINT ck_support_history_source CHECK (
        balance_after BETWEEN 0 AND 100 AND point_delta BETWEEN -100 AND 100
        AND CASE event_type
            WHEN 'initial_supporter_points' THEN
                -- The current grant is 80. The earlier lifecycle trigger granted 100.
                point_delta IN (80, 100) AND balance_after = point_delta
                AND num_nonnulls(rescue_request_id, violation_record_id, source_restore_request_id, performed_by_staff_id) = 0
            WHEN 'rescue_reward' THEN
                point_delta > 0 AND rescue_request_id IS NOT NULL AND performed_by_staff_id IS NOT NULL
                AND num_nonnulls(violation_record_id, source_restore_request_id) = 0
            WHEN 'violation_penalty' THEN
                point_delta < 0 AND violation_record_id IS NOT NULL
                AND num_nonnulls(rescue_request_id, source_restore_request_id) = 0
            WHEN 'restoration' THEN
                point_delta > 0 AND source_restore_request_id IS NOT NULL AND performed_by_staff_id IS NOT NULL
                AND num_nonnulls(rescue_request_id, violation_record_id) = 0
            WHEN 'manual_adjustment' THEN
                point_delta <> 0 AND performed_by_staff_id IS NOT NULL
                AND num_nonnulls(rescue_request_id, violation_record_id, source_restore_request_id) = 0
            WHEN 'reinstatement_adjustment' THEN
                point_delta BETWEEN -50 AND 50 AND point_delta <> 0 AND balance_after = 50
                AND performed_by_staff_id IS NOT NULL
                AND num_nonnulls(rescue_request_id, violation_record_id, source_restore_request_id) = 0
            -- The older schema did not require typed source FKs for penalty or adjustment.
            WHEN 'penalty' THEN
                point_delta < 0 AND num_nonnulls(rescue_request_id, source_restore_request_id) = 0
            WHEN 'adjustment' THEN
                num_nonnulls(rescue_request_id, violation_record_id, source_restore_request_id) = 0
            WHEN 'account_initialization' THEN
                point_delta > 0 AND num_nonnulls(rescue_request_id, violation_record_id, source_restore_request_id, performed_by_staff_id) = 0
            WHEN 'performance_bonus' THEN
                point_delta > 0 AND rescue_request_id IS NOT NULL
                AND num_nonnulls(violation_record_id, source_restore_request_id) = 0
            WHEN 'correction' THEN
                point_delta <> 0 AND num_nonnulls(rescue_request_id, violation_record_id, source_restore_request_id) <= 1
            ELSE false
        END
    ) NOT VALID;

-- Report incompatible row counts by type without exposing IDs or altering records.
DO $$
DECLARE
    source_check text;
    mismatches jsonb;
BEGIN
    SELECT pg_get_expr(conbin, conrelid) INTO STRICT source_check
    FROM pg_constraint
    WHERE conrelid = 'public.support_point_history'::regclass AND conname = 'ck_support_history_source';

    EXECUTE format(
        'SELECT jsonb_object_agg(event_type, entries) FROM (
            SELECT event_type, count(*) AS entries FROM public.support_point_history
            WHERE (%s) IS NOT TRUE GROUP BY event_type
        ) AS invalid', source_check)
    INTO mismatches;

    IF mismatches IS NOT NULL THEN
        RAISE EXCEPTION 'Support Point history requires review. Incompatible counts by event type: %', mismatches;
    END IF;
END;
$$;

ALTER TABLE public.support_point_history
    VALIDATE CONSTRAINT ck_support_history_event_type,
    VALIDATE CONSTRAINT ck_support_history_source;

-- The lifecycle migration normally provides this guard. Validate existing balances in either case.
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conrelid = 'public.supporter_performance'::regclass AND conname = 'ck_supporter_points_range'
    ) THEN
        ALTER TABLE public.supporter_performance
            ADD CONSTRAINT ck_supporter_points_range CHECK (current_support_points BETWEEN 0 AND 100);
    END IF;
    IF EXISTS (
        SELECT 1 FROM public.supporter_performance WHERE current_support_points NOT BETWEEN 0 AND 100
    ) THEN
        RAISE EXCEPTION 'Existing Supporter balances are outside 0..100. Review them before migrating.';
    END IF;
END;
$$;

ALTER TABLE public.supporter_performance VALIDATE CONSTRAINT ck_supporter_points_range;

-- Keep uniqueness per rescue and event. Historical bonuses remain separate from rescue rewards.
CREATE UNIQUE INDEX IF NOT EXISTS ux_support_history_rescue_event
    ON public.support_point_history (rescue_request_id, event_type)
    WHERE event_type IN ('rescue_reward', 'performance_bonus');

CREATE OR REPLACE FUNCTION public.initialize_supporter_points() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.user_type <> 'Supporter' THEN RETURN NEW; END IF;
    IF TG_OP = 'UPDATE' THEN
        IF OLD.user_type IS NOT DISTINCT FROM NEW.user_type OR OLD.supporter_status = 'demoted' THEN
            RETURN NEW;
        END IF;
    END IF;

    WITH initialized AS (
        INSERT INTO public.supporter_performance (supporter_user_id, current_support_points)
        VALUES (NEW.app_user_id, 80)
        ON CONFLICT (supporter_user_id) DO NOTHING
        RETURNING supporter_user_id, current_support_points
    )
    INSERT INTO public.support_point_history
        (supporter_user_id, point_delta, balance_after, event_type, reason, idempotency_key)
    SELECT supporter_user_id, current_support_points, current_support_points, 'initial_supporter_points',
           'Initial points on becoming a Supporter',
           'supporter-initial:' || replace(supporter_user_id::text, '-', '')
    FROM initialized;

    RETURN NEW;
END;
$$;

DROP TRIGGER IF EXISTS trg_initialize_supporter_points ON public.app_user;
CREATE TRIGGER trg_initialize_supporter_points
AFTER INSERT OR UPDATE OF user_type ON public.app_user
FOR EACH ROW EXECUTE FUNCTION public.initialize_supporter_points();

-- Verify before commit. Running the script again produces the same schema.
SELECT conrelid::regclass AS table_name, conname, convalidated, pg_get_constraintdef(oid) AS definition
FROM pg_constraint
WHERE (conrelid = 'public.support_point_history'::regclass AND conname IN (
           'ck_support_history_event_type', 'ck_support_history_source', 'support_point_history_idempotency_key_key'
       ))
   OR (conrelid = 'public.supporter_performance'::regclass AND conname = 'ck_supporter_points_range')
ORDER BY table_name, conname;

SELECT indexname, indexdef
FROM pg_indexes
WHERE schemaname = 'public' AND tablename = 'support_point_history' AND indexname LIKE 'ux_support_history_%'
ORDER BY indexname;

SELECT tgname, tgenabled, pg_get_triggerdef(oid)
FROM pg_trigger
WHERE tgrelid = 'public.app_user'::regclass AND tgname = 'trg_initialize_supporter_points';

SELECT event_type, count(*) AS entries
FROM public.support_point_history
GROUP BY event_type
ORDER BY event_type;

COMMIT;
