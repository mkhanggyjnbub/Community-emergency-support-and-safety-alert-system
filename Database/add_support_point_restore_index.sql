CREATE UNIQUE INDEX IF NOT EXISTS ux_restore_request_pending_support_history
    ON point_restore_request(requester_user_id, support_point_history_id)
    WHERE status = 'pending' AND support_point_history_id IS NOT NULL;
