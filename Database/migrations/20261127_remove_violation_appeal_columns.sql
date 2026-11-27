BEGIN;
SET LOCAL lock_timeout = '5s';

LOCK TABLE violation_record, credibility_history, point_restore_request IN SHARE ROW EXCLUSIVE MODE;

DO $migration$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_attribute WHERE attrelid = 'violation_record'::regclass
          AND attname = 'appeal_reason' AND NOT attisdropped
    ) THEN
        RETURN;
    END IF;

    IF EXISTS (
        SELECT 1
        FROM violation_record v
        WHERE (v.appeal_reason IS NOT NULL OR v.appeal_submitted_at IS NOT NULL OR v.supporter_suspension_until IS NOT NULL)
          AND (
              (SELECT count(*) FROM credibility_history h
               WHERE h.violation_record_id = v.violation_record_id AND h.user_id = v.user_id
                 AND (h.idempotency_key LIKE 'report-penalty:%' OR h.idempotency_key LIKE 'violation:%')) <> 1
              OR (v.supporter_suspension_until IS NOT NULL AND
                  v.supporter_suspension_until <> COALESCE(v.resolved_at, v.created_at) + interval '168 hours')
              OR (v.appeal_submitted_at IS NOT NULL AND NULLIF(btrim(v.appeal_reason), '') IS NULL)
              OR (v.appeal_decision IS NOT NULL AND (v.appeal_submitted_at IS NULL OR v.appeal_reviewed_at IS NULL))
              OR (v.appeal_decision IS NOT NULL AND v.appeal_decision NOT IN ('accepted', 'rejected'))
              OR EXISTS (
                  SELECT 1 FROM point_restore_request p
                  LEFT JOIN credibility_history h ON h.history_id = p.credibility_history_id
                  LEFT JOIN support_point_history sp ON sp.support_point_history_id = p.support_point_history_id
                  WHERE h.violation_record_id = v.violation_record_id OR sp.violation_record_id = v.violation_record_id
              )
          )
    ) THEN
        RAISE EXCEPTION 'Existing penalty appeal data needs reconciliation; no columns were removed.';
    END IF;

    UPDATE credibility_history h
    SET idempotency_key = CASE WHEN v.supporter_suspension_until IS NULL THEN 'appealable:' ELSE 'appealable:supporter:' END
        || h.idempotency_key
    FROM violation_record v
    WHERE h.violation_record_id = v.violation_record_id AND h.user_id = v.user_id
      AND (h.idempotency_key LIKE 'report-penalty:%' OR h.idempotency_key LIKE 'violation:%')
      AND (v.appeal_reason IS NOT NULL OR v.appeal_submitted_at IS NOT NULL OR v.supporter_suspension_until IS NOT NULL);

    INSERT INTO point_restore_request (
        requester_user_id, credibility_history_id, request_content, status, created_at,
        reviewed_at, reviewed_by_staff_id, review_note, restored_points
    )
    SELECT v.user_id, h.history_id, v.appeal_reason,
           CASE v.appeal_decision WHEN 'accepted' THEN 'approved' WHEN 'rejected' THEN 'rejected' ELSE 'pending' END,
           v.appeal_submitted_at, v.appeal_reviewed_at, v.appeal_reviewed_by_staff_id, v.appeal_review_note,
           CASE WHEN v.appeal_decision = 'accepted' THEN (
               SELECT COALESCE(sum(refund.point_delta), 0)::int FROM credibility_history refund
               WHERE refund.idempotency_key = 'penalty-appeal:' || replace(v.violation_record_id::text, '-', '')
           ) END
    FROM violation_record v
    JOIN credibility_history h ON h.violation_record_id = v.violation_record_id AND h.user_id = v.user_id
                              AND h.idempotency_key LIKE 'appealable:%'
    WHERE v.appeal_submitted_at IS NOT NULL;
END
$migration$;

DROP INDEX IF EXISTS ix_violation_appeal_owner;
DROP INDEX IF EXISTS ix_violation_appeal_submitted_at;

ALTER TABLE violation_record
    DROP COLUMN IF EXISTS supporter_suspension_until,
    DROP COLUMN IF EXISTS appeal_reason,
    DROP COLUMN IF EXISTS appeal_submitted_at,
    DROP COLUMN IF EXISTS appeal_decision,
    DROP COLUMN IF EXISTS appeal_review_note,
    DROP COLUMN IF EXISTS appeal_reviewed_at,
    DROP COLUMN IF EXISTS appeal_reviewed_by_staff_id;

COMMIT;
