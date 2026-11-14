BEGIN;

-- Keep the first accepted primary assignment if historical data already contains
-- multiple active primary Supporters for the same SOS.
WITH ranked_primary_assignments AS (
    SELECT
        rescue_request_id,
        row_number() OVER (
            PARTITION BY sos_request_id
            ORDER BY
                COALESCE(responded_at, assigned_at),
                assigned_at,
                rescue_request_id
        ) AS assignment_order
    FROM public.rescue_request
    WHERE additional_rescue_request_id IS NULL
      AND status IN ('pending', 'accepted', 'en_route', 'arrived', 'pending_review')
)
UPDATE public.rescue_request AS rescue
SET status = 'cancelled',
    cancel_reason = COALESCE(
        NULLIF(btrim(rescue.cancel_reason), ''),
        'A different Supporter accepted this SOS first.'),
    cancelled_at = COALESCE(rescue.cancelled_at, clock_timestamp())
FROM ranked_primary_assignments AS ranked
WHERE rescue.rescue_request_id = ranked.rescue_request_id
  AND ranked.assignment_order > 1;

CREATE UNIQUE INDEX IF NOT EXISTS ux_active_primary_rescue_per_sos
    ON public.rescue_request (sos_request_id)
    WHERE additional_rescue_request_id IS NULL
      AND status IN ('pending', 'accepted', 'en_route', 'arrived', 'pending_review');

COMMIT;
