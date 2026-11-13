BEGIN;

-- Reconcile legacy assignments left open after their parent SOS was closed.
-- They must not keep the Supporter busy or block the uniqueness rule below.
UPDATE rescue_request AS rescue
SET status = 'cancelled',
    cancel_reason = COALESCE(
        NULLIF(btrim(rescue.cancel_reason), ''),
        'The SOS request is no longer active.')
FROM sos_request AS sos
WHERE sos.sos_request_id = rescue.sos_request_id
  AND rescue.status IN ('pending', 'accepted', 'en_route', 'arrived')
  AND sos.status NOT IN ('pending', 'active');

CREATE UNIQUE INDEX IF NOT EXISTS ux_active_rescue_per_supporter
    ON rescue_request (supporter_user_id)
    WHERE status IN ('pending', 'accepted', 'en_route', 'arrived');

COMMIT;
