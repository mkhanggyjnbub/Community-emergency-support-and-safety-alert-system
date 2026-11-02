-- Prepared for review only. This file has NOT been applied to a database.
-- Incremental PostgreSQL migration for an existing public.report table.
-- SOS uses ON DELETE CASCADE, matching the existing map/comment report targets.
-- Deleting an SOS will therefore delete reports that reference that SOS.
-- No new timestamp column: eligibility will use sos_request.triggered_at.
-- The resolved OR >= 1 hour rule must be enforced by the report API; this
-- migration does not add a trigger, enable SOS reporting, or change SOS status.

BEGIN;

SET LOCAL lock_timeout = '5s';

ALTER TABLE public.report
    ADD COLUMN IF NOT EXISTS sos_request_id uuid;

-- Rebuild atomically so existing targets remain valid and every report still
-- has exactly one target. Re-running the script keeps the same definitions.
ALTER TABLE public.report
    DROP CONSTRAINT IF EXISTS ck_report_target,
    DROP CONSTRAINT IF EXISTS fk_report_sos;

ALTER TABLE public.report
    ADD CONSTRAINT ck_report_target CHECK (
        num_nonnulls(
            checkpoint_id,
            route_id,
            zone_id,
            comment_id,
            reported_app_user_id,
            reported_staff_id,
            sos_request_id
        ) = 1
    ),
    ADD CONSTRAINT fk_report_sos
        FOREIGN KEY (sos_request_id)
        REFERENCES public.sos_request (sos_request_id)
        ON DELETE CASCADE;

CREATE INDEX IF NOT EXISTS ix_report_sos
    ON public.report (sos_request_id, created_at DESC, report_id DESC)
    WHERE sos_request_id IS NOT NULL;

COMMENT ON COLUMN public.report.sos_request_id IS
    'SOS target of this report; exactly one report target must be populated.';

COMMIT;

-- Optional read-only verification after applying the migration.
SELECT column_name, data_type, is_nullable
FROM information_schema.columns
WHERE table_schema = 'public'
    AND table_name = 'report'
    AND column_name = 'sos_request_id';

SELECT conname, pg_get_constraintdef(oid) AS definition
FROM pg_constraint
WHERE conrelid = 'public.report'::regclass
    AND conname IN ('ck_report_target', 'fk_report_sos')
ORDER BY conname;

SELECT indexname, indexdef
FROM pg_indexes
WHERE schemaname = 'public'
    AND tablename = 'report'
    AND indexname = 'ix_report_sos';
