BEGIN;

ALTER TABLE public.rescue_request
    ADD COLUMN IF NOT EXISTS cancelled_at timestamptz;

UPDATE public.rescue_request
SET cancel_reason = COALESCE(
        NULLIF(btrim(cancel_reason), ''),
        'Legacy cancellation record.'),
    cancelled_at = COALESCE(completed_at, responded_at, assigned_at)
WHERE status = 'cancelled'
  AND (
      NULLIF(btrim(cancel_reason), '') IS NULL
      OR cancelled_at IS NULL
  );

ALTER TABLE public.rescue_request
    DROP CONSTRAINT IF EXISTS ck_rescue_cancellation_details;

ALTER TABLE public.rescue_request
    ADD CONSTRAINT ck_rescue_cancellation_details CHECK (
        status <> 'cancelled'
        OR (
            NULLIF(btrim(cancel_reason), '') IS NOT NULL
            AND cancelled_at IS NOT NULL
        )
    );

COMMIT;
