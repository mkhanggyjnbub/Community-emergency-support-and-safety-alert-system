BEGIN;

CREATE TABLE IF NOT EXISTS public.additional_rescue_request (
    additional_rescue_request_id uuid PRIMARY KEY DEFAULT uuidv7(),
    sos_request_id uuid NOT NULL,
    requesting_rescue_request_id uuid NOT NULL,
    requesting_supporter_user_id uuid NOT NULL,
    reason varchar(500) NOT NULL CHECK (NULLIF(btrim(reason), '') IS NOT NULL),
    requested_supporter_count integer NOT NULL CHECK (requested_supporter_count BETWEEN 1 AND 2),
    accepted_supporter_count integer NOT NULL DEFAULT 0,
    status varchar(20) NOT NULL DEFAULT 'active'
        CHECK (status IN ('active', 'fulfilled', 'expired', 'cancelled')),
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    expires_at timestamptz NOT NULL,
    fulfilled_at timestamptz,
    CONSTRAINT ck_additional_rescue_accepted_count CHECK (
        accepted_supporter_count BETWEEN 0 AND requested_supporter_count
    ),
    CONSTRAINT fk_additional_rescue_sos FOREIGN KEY (sos_request_id)
        REFERENCES public.sos_request(sos_request_id) ON DELETE CASCADE,
    CONSTRAINT fk_additional_rescue_requesting_rescue FOREIGN KEY (requesting_rescue_request_id)
        REFERENCES public.rescue_request(rescue_request_id) ON DELETE CASCADE,
    CONSTRAINT fk_additional_rescue_requesting_supporter FOREIGN KEY (requesting_supporter_user_id)
        REFERENCES public.app_user(app_user_id) ON DELETE RESTRICT
);

ALTER TABLE public.rescue_request
    ADD COLUMN IF NOT EXISTS additional_rescue_request_id uuid;

ALTER TABLE public.rescue_request
    DROP CONSTRAINT IF EXISTS fk_rescue_additional_request;

ALTER TABLE public.rescue_request
    ADD CONSTRAINT fk_rescue_additional_request
    FOREIGN KEY (additional_rescue_request_id)
    REFERENCES public.additional_rescue_request(additional_rescue_request_id)
    ON DELETE SET NULL;

CREATE INDEX IF NOT EXISTS ix_additional_rescue_sos
    ON public.additional_rescue_request (sos_request_id);

CREATE UNIQUE INDEX IF NOT EXISTS ux_additional_rescue_active_request
    ON public.additional_rescue_request (requesting_rescue_request_id)
    WHERE status = 'active';

COMMIT;
