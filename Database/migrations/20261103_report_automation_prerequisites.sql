-- Run manually. Only makes the handling staff optional for system decisions.
-- Does not approve reports, deduct points, or change SOS visibility/status.
BEGIN;
SET LOCAL lock_timeout = '5s';

ALTER TABLE public.violation_record ALTER COLUMN handled_by_staff_id DROP NOT NULL;
COMMENT ON COLUMN public.violation_record.handled_by_staff_id IS
    'Staff handling a manual decision; NULL for an automatic system decision.';

COMMIT;

-- Read-only verification: is_nullable must be YES.
SELECT table_name, column_name, is_nullable
FROM information_schema.columns
WHERE table_schema = 'public' AND table_name = 'violation_record'
    AND column_name = 'handled_by_staff_id';
