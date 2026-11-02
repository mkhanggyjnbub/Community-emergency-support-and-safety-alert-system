-- Prepared only: applies to future inserts/promotions; no existing-user backfill.
BEGIN;
SET LOCAL lock_timeout = '5s';
ALTER TABLE public.app_user ALTER COLUMN credibility_score SET DEFAULT 100;
CREATE OR REPLACE FUNCTION public.initialize_supporter_points() RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE old_balance integer;
BEGIN
    IF NEW.user_type <> 'Supporter' THEN RETURN NEW; END IF;
    IF TG_OP = 'UPDATE' THEN
        IF OLD.user_type IS NOT DISTINCT FROM NEW.user_type THEN RETURN NEW; END IF;
    END IF;
    SELECT current_support_points INTO old_balance FROM public.supporter_performance
        WHERE supporter_user_id = NEW.app_user_id FOR UPDATE;
    old_balance := COALESCE(old_balance, 0);
    INSERT INTO public.supporter_performance (supporter_user_id, current_support_points)
        VALUES (NEW.app_user_id, 100)
        ON CONFLICT (supporter_user_id) DO UPDATE
        SET current_support_points = 100, updated_at = clock_timestamp();
    INSERT INTO public.support_point_history
        (supporter_user_id, point_delta, balance_after, event_type, reason, idempotency_key)
    VALUES (NEW.app_user_id, 100 - old_balance, 100, 'adjustment',
        'Initial points on becoming a Supporter', 'supporter-initial:' || NEW.app_user_id || ':' || uuidv7());
    RETURN NEW;
END;
$$;
DROP TRIGGER IF EXISTS trg_initialize_supporter_points ON public.app_user;
CREATE TRIGGER trg_initialize_supporter_points AFTER INSERT OR UPDATE OF user_type ON public.app_user
FOR EACH ROW EXECUTE FUNCTION public.initialize_supporter_points();
COMMIT;
