-- The Backend now grants initial Support Points inside the promotion transaction.
BEGIN;
SET LOCAL lock_timeout = '5s';

DROP TRIGGER IF EXISTS trg_initialize_supporter_points ON public.app_user;
DROP FUNCTION IF EXISTS public.initialize_supporter_points();

COMMIT;
