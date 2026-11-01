-- UC-23.4: prevent concurrent duplicate pending restore requests for one deduction.
CREATE UNIQUE INDEX IF NOT EXISTS ux_restore_request_pending_cred_history
    ON point_restore_request(requester_user_id, credibility_history_id)
    WHERE status = 'pending' AND credibility_history_id IS NOT NULL;
