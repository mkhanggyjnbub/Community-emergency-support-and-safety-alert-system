BEGIN;

ALTER TABLE public.sos_request
    DROP CONSTRAINT IF EXISTS sos_request_status_check;
ALTER TABLE public.sos_request
    ADD CONSTRAINT sos_request_status_check
    CHECK (status IN ('pending', 'active', 'pending_confirmation', 'resolved', 'cancelled', 'false_alarm'));

ALTER TABLE public.rescue_request
    DROP CONSTRAINT IF EXISTS rescue_request_status_check;
ALTER TABLE public.rescue_request
    ADD CONSTRAINT rescue_request_status_check
    CHECK (status IN ('pending', 'accepted', 'en_route', 'arrived', 'reserved', 'pending_review', 'completed', 'rejected', 'declined', 'cancelled'));

CREATE TABLE IF NOT EXISTS public.sos_completion_confirmation (
    confirmation_id uuid PRIMARY KEY DEFAULT uuidv7(),
    sos_request_id uuid NOT NULL,
    initiated_by_rescue_request_id uuid NOT NULL,
    attempt_number integer NOT NULL CHECK (attempt_number > 0),
    status varchar(30) NOT NULL DEFAULT 'pending'
        CHECK (status IN ('pending', 'customer_confirmed', 'continued', 'auto_closed')),
    started_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    expires_at timestamptz NOT NULL,
    responded_at timestamptz,
    continue_reason varchar(100),
    continue_description varchar(1000),
    continue_evidence_url varchar(2048),
    CONSTRAINT fk_sos_completion_sos FOREIGN KEY (sos_request_id)
        REFERENCES public.sos_request(sos_request_id) ON DELETE CASCADE,
    CONSTRAINT fk_sos_completion_rescue FOREIGN KEY (initiated_by_rescue_request_id)
        REFERENCES public.rescue_request(rescue_request_id) ON DELETE RESTRICT,
    CONSTRAINT ck_sos_completion_expiry CHECK (expires_at > started_at),
    CONSTRAINT ck_sos_completion_response CHECK (
        (status = 'pending' AND responded_at IS NULL)
        OR (status <> 'pending' AND responded_at IS NOT NULL)
    ),
    CONSTRAINT ck_sos_completion_continue_reason CHECK (
        status <> 'continued' OR NULLIF(btrim(continue_reason), '') IS NOT NULL
    )
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_sos_completion_attempt
    ON public.sos_completion_confirmation (sos_request_id, attempt_number);
CREATE UNIQUE INDEX IF NOT EXISTS ux_sos_completion_pending
    ON public.sos_completion_confirmation (sos_request_id)
    WHERE status = 'pending';
CREATE INDEX IF NOT EXISTS ix_sos_completion_expiry
    ON public.sos_completion_confirmation (status, expires_at)
    WHERE status = 'pending';

DROP INDEX IF EXISTS public.ix_sos_active;
CREATE INDEX ix_sos_active
    ON public.sos_request (status, triggered_at)
    WHERE status IN ('pending', 'active', 'pending_confirmation');

DROP INDEX IF EXISTS public.ux_open_rescue_assignment;
CREATE UNIQUE INDEX ux_open_rescue_assignment
    ON public.rescue_request (sos_request_id, supporter_user_id)
    WHERE status IN ('pending', 'accepted', 'en_route', 'arrived', 'reserved', 'pending_review');

DROP INDEX IF EXISTS public.ux_active_primary_rescue_per_sos;
CREATE UNIQUE INDEX ux_active_primary_rescue_per_sos
    ON public.rescue_request (sos_request_id)
    WHERE additional_rescue_request_id IS NULL
      AND status IN ('pending', 'accepted', 'en_route', 'arrived', 'reserved', 'pending_review');

DROP INDEX IF EXISTS public.ux_active_rescue_per_supporter;
CREATE UNIQUE INDEX ux_active_rescue_per_supporter
    ON public.rescue_request (supporter_user_id)
    WHERE status IN ('pending', 'accepted', 'en_route', 'arrived', 'reserved');

COMMIT;
