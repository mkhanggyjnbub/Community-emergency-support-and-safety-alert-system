-- Local/test accounts only. All 25 accounts use password 1.
-- Run after applying the current schema and migrations.
-- Existing accounts with these emails are preserved.
BEGIN;

DO $seed$
DECLARE
    test_password_hash constant text := '$2a$12$lUq.AggIZRqtOJ7SrfIeO.z5CWeDNMF.AkkSE1DIW7DBUSi.1v2my';
BEGIN
    INSERT INTO public.staff
        (staff_code, position, email, full_name, status, email_verified_at,
         must_change_password, password_hash)
    SELECT upper(role.prefix) || '-' || replace(gen_random_uuid()::text, '-', ''),
           role.position, account.email, role.position || ' ' || n,
           'active', clock_timestamp(), false, test_password_hash
    FROM (VALUES ('a', 'Administrator'), ('d', 'Dispatcher'), ('m', 'MapModerator'))
        AS role(prefix, position)
    CROSS JOIN generate_series(1, 5) AS series(n)
    CROSS JOIN LATERAL (VALUES (role.prefix || n || '@g.c')) AS account(email)
    WHERE NOT EXISTS (SELECT 1 FROM public.staff existing WHERE lower(existing.email) = account.email)
      AND NOT EXISTS (SELECT 1 FROM public.app_user existing WHERE lower(existing.email) = account.email)
    ON CONFLICT (email) DO NOTHING;

    WITH new_users AS (
        INSERT INTO public.app_user
            (connection_code, user_type, credibility_score, supporter_status, email,
             full_name, status, email_verified_at, password_hash)
        SELECT upper(role.prefix) || '-' || replace(gen_random_uuid()::text, '-', ''),
               role.user_type, 100, CASE WHEN role.user_type = 'Supporter' THEN 'active' END,
               account.email, role.user_type || ' ' || n, 'active', clock_timestamp(), test_password_hash
        FROM (VALUES ('s', 'Supporter'), ('c', 'Customer')) AS role(prefix, user_type)
        CROSS JOIN generate_series(1, 5) AS series(n)
        CROSS JOIN LATERAL (VALUES (role.prefix || n || '@g.c')) AS account(email)
        WHERE NOT EXISTS (SELECT 1 FROM public.app_user existing WHERE lower(existing.email) = account.email)
          AND NOT EXISTS (SELECT 1 FROM public.staff existing WHERE lower(existing.email) = account.email)
        ON CONFLICT (email) DO NOTHING
        RETURNING app_user_id, user_type
    ), initialized AS (
        INSERT INTO public.supporter_performance (supporter_user_id, current_support_points)
        SELECT app_user_id, 100 FROM new_users WHERE user_type = 'Supporter'
        ON CONFLICT (supporter_user_id) DO NOTHING
        RETURNING supporter_user_id, current_support_points
    )
    INSERT INTO public.support_point_history
        (supporter_user_id, point_delta, balance_after, event_type, reason, idempotency_key)
    SELECT supporter_user_id, current_support_points, current_support_points,
           'account_initialization', 'Initial points on becoming a Supporter',
           'supporter-initial:' || replace(supporter_user_id::text, '-', '')
    FROM initialized
    ON CONFLICT (idempotency_key) DO NOTHING;
END;
$seed$;

COMMIT;
