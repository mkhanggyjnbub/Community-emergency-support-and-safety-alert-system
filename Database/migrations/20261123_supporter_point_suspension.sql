BEGIN;

-- Backfill once when adding the deadline. Rerunning this migration must not restart an expired suspension.
DO $$
DECLARE starts_at timestamptz := statement_timestamp();
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'public' AND table_name = 'app_user'
          AND column_name = 'supporter_suspended_until'
    ) THEN
        ALTER TABLE public.app_user ADD COLUMN supporter_suspended_until timestamptz;

        UPDATE public.app_user AS account
        SET supporter_status = 'suspended',
            supporter_suspended_until = starts_at + interval '168 hours',
            is_available_for_support = false,
            updated_at = starts_at
        FROM public.supporter_performance AS performance
        WHERE account.app_user_id = performance.supporter_user_id
          AND account.user_type = 'Supporter'
          AND account.supporter_status = 'active'
          AND performance.current_support_points < 30;
    END IF;
END $$;

CREATE INDEX IF NOT EXISTS ix_app_user_supporter_suspended_until
    ON public.app_user (supporter_suspended_until) WHERE supporter_suspended_until IS NOT NULL;

COMMIT;
