-- Supports paginated rescue history for a Supporter, newest assignments first.
CREATE INDEX IF NOT EXISTS ix_rescue_supporter_assigned_at
    ON public.rescue_request (supporter_user_id, assigned_at DESC);
