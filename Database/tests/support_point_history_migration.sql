-- Run with psql on an empty disposable PostgreSQL database named sos_support_points_test.
\set ON_ERROR_STOP on
SELECT current_database() = 'sos_support_points_test' AND inet_server_addr() IN ('127.0.0.1', '::1') AS isolated_test \gset
\if :isolated_test
\else
    \echo 'Use an empty loopback database named sos_support_points_test.'
    DO $$ BEGIN RAISE EXCEPTION 'Unsafe database for migration fixture'; END $$;
\endif

CREATE TABLE public.app_user (
    app_user_id uuid PRIMARY KEY,
    user_type text NOT NULL,
    supporter_status text
);
CREATE TABLE public.supporter_performance (
    supporter_user_id uuid PRIMARY KEY REFERENCES public.app_user,
    current_support_points integer NOT NULL,
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp()
);
CREATE TABLE public.staff (staff_id uuid PRIMARY KEY);
CREATE TABLE public.rescue_request (rescue_request_id uuid PRIMARY KEY);
CREATE TABLE public.violation_record (violation_record_id uuid PRIMARY KEY);
CREATE TABLE public.point_restore_request (restore_request_id uuid PRIMARY KEY);
CREATE TABLE public.support_point_history (
    support_point_history_id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    supporter_user_id uuid NOT NULL REFERENCES public.app_user,
    rescue_request_id uuid REFERENCES public.rescue_request,
    violation_record_id uuid UNIQUE REFERENCES public.violation_record,
    source_restore_request_id uuid UNIQUE REFERENCES public.point_restore_request,
    performed_by_staff_id uuid REFERENCES public.staff,
    point_delta integer NOT NULL,
    balance_after integer NOT NULL,
    event_type varchar(30) NOT NULL,
    idempotency_key text NOT NULL UNIQUE,
    reason text NOT NULL,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp()
);
ALTER TABLE public.point_restore_request
    ADD COLUMN support_point_history_id uuid REFERENCES public.support_point_history;

INSERT INTO public.app_user VALUES
    ('00000000-0000-0000-0000-000000000001', 'Customer', NULL),
    ('00000000-0000-0000-0000-000000000002', 'Customer', 'demoted'),
    ('00000000-0000-0000-0000-000000000003', 'Customer', NULL),
    ('00000000-0000-0000-0000-000000000004', 'Supporter', 'active');
INSERT INTO public.supporter_performance (supporter_user_id, current_support_points) VALUES
    ('00000000-0000-0000-0000-000000000002', 20),
    ('00000000-0000-0000-0000-000000000004', 80);
INSERT INTO public.staff VALUES ('00000000-0000-0000-0000-000000000011');
INSERT INTO public.rescue_request VALUES ('00000000-0000-0000-0000-000000000012');
INSERT INTO public.violation_record VALUES ('00000000-0000-0000-0000-000000000013');
INSERT INTO public.support_point_history (
    supporter_user_id, performed_by_staff_id, point_delta, balance_after, event_type, idempotency_key, reason
) VALUES (
    '00000000-0000-0000-0000-000000000002', '00000000-0000-0000-0000-000000000011',
    -80, 20, 'manual_adjustment', 'existing-adjustment', 'Historical staff adjustment'
);
INSERT INTO public.support_point_history (
    supporter_user_id, point_delta, balance_after, event_type, idempotency_key, reason
) VALUES (
    '00000000-0000-0000-0000-000000000002', 100, 100, 'initial_supporter_points',
    'supporter-initial:00000000-0000-0000-0000-000000000002', 'Historical grant'
), (
    '00000000-0000-0000-0000-000000000004', 80, 80, 'adjustment',
    'supporter-initial:00000000000000000000000000000004', 'Historical Backend grant'
);

-- Simulate a database with rows from older writers and both checks enforced on new rows.
ALTER TABLE public.support_point_history
    ADD CONSTRAINT ck_support_history_event_type CHECK (event_type IN (
        'rescue_reward', 'penalty', 'restoration', 'adjustment', 'manual_adjustment',
        'violation_penalty', 'initial_supporter_points', 'reinstatement_adjustment'
    )) NOT VALID,
    ADD CONSTRAINT ck_support_history_source CHECK (event_type IN (
        'account_initialization', 'rescue_reward', 'performance_bonus', 'violation_penalty',
        'restoration', 'manual_adjustment', 'correction'
    )) NOT VALID;
CREATE TEMP TABLE previous_history AS TABLE public.support_point_history;
CREATE TEMP TABLE previous_performance AS TABLE public.supporter_performance;

\ir ../migrations/20261125_align_support_point_history.sql
\ir ../migrations/20261125_align_support_point_history.sql

DO $$
DECLARE
    first_customer constant uuid := '00000000-0000-0000-0000-000000000001';
    former_supporter constant uuid := '00000000-0000-0000-0000-000000000002';
    returning_customer constant uuid := '00000000-0000-0000-0000-000000000003';
    existing_supporter constant uuid := '00000000-0000-0000-0000-000000000004';
    direct_supporter constant uuid := '00000000-0000-0000-0000-000000000005';
    actor constant uuid := '00000000-0000-0000-0000-000000000011';
    rescue constant uuid := '00000000-0000-0000-0000-000000000012';
    violation constant uuid := '00000000-0000-0000-0000-000000000013';
    restoration constant uuid := '00000000-0000-0000-0000-000000000014';
    failed_constraint text;
BEGIN
    ASSERT (SELECT count(*) FROM public.support_point_history) = (SELECT count(*) FROM previous_history);
    ASSERT NOT EXISTS (TABLE previous_history EXCEPT TABLE public.support_point_history);
    ASSERT (SELECT count(*) FROM public.supporter_performance) = (SELECT count(*) FROM previous_performance);
    ASSERT NOT EXISTS (TABLE previous_performance EXCEPT TABLE public.supporter_performance);
    RAISE NOTICE 'PASS: migration preserves existing history and balances and can be rerun';

    UPDATE public.app_user SET user_type = 'Supporter', supporter_status = 'active' WHERE app_user_id = first_customer;
    UPDATE public.app_user SET user_type = 'Supporter' WHERE app_user_id = first_customer;
    INSERT INTO public.app_user VALUES (direct_supporter, 'Supporter', 'active');
    ASSERT (SELECT count(*) FROM public.supporter_performance
            WHERE supporter_user_id IN (first_customer, direct_supporter) AND current_support_points = 80) = 2;
    ASSERT (SELECT count(*) FROM public.support_point_history
            WHERE supporter_user_id IN (first_customer, direct_supporter)
              AND event_type = 'initial_supporter_points' AND point_delta = 80 AND balance_after = 80
              AND idempotency_key = 'supporter-initial:' || replace(supporter_user_id::text, '-', '')) = 2;
    RAISE NOTICE 'PASS: new Supporter and first promotion receive exactly one 80-point grant each';

    UPDATE public.supporter_performance SET current_support_points = 50 WHERE supporter_user_id = former_supporter;
    INSERT INTO public.support_point_history
        (supporter_user_id, performed_by_staff_id, point_delta, balance_after, event_type, idempotency_key, reason)
    VALUES (former_supporter, actor, 30, 50, 'reinstatement_adjustment', 'reinstate', 'Dispatcher approved');
    UPDATE public.app_user SET user_type = 'Supporter', supporter_status = 'probation' WHERE app_user_id = former_supporter;
    ASSERT (SELECT current_support_points FROM public.supporter_performance WHERE supporter_user_id = former_supporter) = 50;
    ASSERT (SELECT count(*) FROM public.support_point_history
        WHERE supporter_user_id = former_supporter AND event_type = 'initial_supporter_points') = 1;
    RAISE NOTICE 'PASS: reinstatement keeps 50 and skips the initial grant';

    INSERT INTO public.support_point_history
        (supporter_user_id, rescue_request_id, performed_by_staff_id, point_delta, balance_after, event_type, idempotency_key, reason)
    VALUES (existing_supporter, rescue, actor, 10, 90, 'rescue_reward', 'reward', 'Dispatcher approved');
    BEGIN
        INSERT INTO public.support_point_history
            (supporter_user_id, rescue_request_id, performed_by_staff_id, point_delta, balance_after, event_type, idempotency_key, reason)
        VALUES (existing_supporter, rescue, actor, 10, 100, 'rescue_reward', 'another-key', 'Duplicate rescue');
        RAISE EXCEPTION 'Duplicate rescue reward accepted';
    EXCEPTION WHEN unique_violation THEN
        GET STACKED DIAGNOSTICS failed_constraint = CONSTRAINT_NAME;
        ASSERT failed_constraint = 'ux_support_history_rescue_event';
    END;
    RAISE NOTICE 'PASS: rescue source accepted and duplicate rescue blocked even with a different key';

    INSERT INTO public.support_point_history
        (supporter_user_id, violation_record_id, point_delta, balance_after, event_type, idempotency_key, reason)
    VALUES (existing_supporter, violation, -20, 70, 'violation_penalty', 'deduction', 'Automated deduction');
    INSERT INTO public.point_restore_request (restore_request_id, support_point_history_id)
    SELECT restoration, support_point_history_id FROM public.support_point_history WHERE idempotency_key = 'deduction';
    INSERT INTO public.support_point_history
        (supporter_user_id, source_restore_request_id, performed_by_staff_id, point_delta, balance_after, event_type, idempotency_key, reason)
    VALUES (existing_supporter, restoration, actor, 10, 80, 'restoration', 'restore', 'Staff approved restoration');
    INSERT INTO public.support_point_history
        (supporter_user_id, performed_by_staff_id, point_delta, balance_after, event_type, idempotency_key, reason)
    VALUES (existing_supporter, actor, -5, 75, 'manual_adjustment', 'manual', 'Staff correction'),
           (existing_supporter, NULL, 0, 100, 'adjustment', 'legacy-adjustment', 'Historical reset');
    RAISE NOTICE 'PASS: violation deduction, restoration, staff adjustment and legacy adjustment accepted';

    BEGIN
        INSERT INTO public.support_point_history
            (supporter_user_id, point_delta, balance_after, event_type, idempotency_key, reason)
        VALUES (existing_supporter, 1, 80, 'unrecognized', 'bad-type', 'Invalid event');
        RAISE EXCEPTION 'Unknown event accepted';
    EXCEPTION WHEN check_violation THEN
        GET STACKED DIAGNOSTICS failed_constraint = CONSTRAINT_NAME;
        ASSERT failed_constraint = 'ck_support_history_event_type';
    END;
    BEGIN
        INSERT INTO public.support_point_history
            (supporter_user_id, point_delta, balance_after, event_type, idempotency_key, reason)
        VALUES (existing_supporter, 1, 80, 'manual_adjustment', 'bad-source', 'Missing staff');
        RAISE EXCEPTION 'Manual adjustment without staff accepted';
    EXCEPTION WHEN check_violation THEN
        GET STACKED DIAGNOSTICS failed_constraint = CONSTRAINT_NAME;
        ASSERT failed_constraint = 'ck_support_history_source';
    END;
    BEGIN
        INSERT INTO public.support_point_history
            (supporter_user_id, violation_record_id, point_delta, balance_after, event_type, idempotency_key, reason)
        VALUES (existing_supporter, violation, 1, 80, 'violation_penalty', 'bad-delta', 'Invalid delta');
        RAISE EXCEPTION 'Positive penalty accepted';
    EXCEPTION WHEN check_violation THEN
        GET STACKED DIAGNOSTICS failed_constraint = CONSTRAINT_NAME;
        ASSERT failed_constraint = 'ck_support_history_source';
    END;
    BEGIN
        UPDATE public.supporter_performance SET current_support_points = 101 WHERE supporter_user_id = existing_supporter;
        RAISE EXCEPTION 'Out-of-range balance accepted';
    EXCEPTION WHEN check_violation THEN
        GET STACKED DIAGNOSTICS failed_constraint = CONSTRAINT_NAME;
        ASSERT failed_constraint = 'ck_supporter_points_range';
    END;
    RAISE NOTICE 'PASS: unknown type, invalid source, invalid delta and out-of-range balance rejected';

    -- Force a history failure inside the trigger after it attempts the performance insert.
    INSERT INTO public.support_point_history
        (supporter_user_id, point_delta, balance_after, event_type, idempotency_key, reason)
    VALUES (returning_customer, 100, 100, 'initial_supporter_points',
            'supporter-initial:' || replace(returning_customer::text, '-', ''), 'Existing key');
    BEGIN
        UPDATE public.app_user SET user_type = 'Supporter', supporter_status = 'active' WHERE app_user_id = returning_customer;
        RAISE EXCEPTION 'Duplicate initialization key accepted';
    EXCEPTION WHEN unique_violation THEN
        GET STACKED DIAGNOSTICS failed_constraint = CONSTRAINT_NAME;
        ASSERT failed_constraint = 'support_point_history_idempotency_key_key';
    END;
    ASSERT (SELECT user_type FROM public.app_user WHERE app_user_id = returning_customer) = 'Customer';
    ASSERT NOT EXISTS (SELECT FROM public.supporter_performance WHERE supporter_user_id = returning_customer);
    RAISE NOTICE 'PASS: duplicate idempotency key rolls back role and performance';
END;
$$;
