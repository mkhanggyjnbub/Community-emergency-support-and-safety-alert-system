-- Development/demo data repair for UC-23.4.
-- This closes the pre-seeded pending request so the demo customer can submit a new one.
-- Safe to run repeatedly; it only targets the fixed demo record while it is pending.
UPDATE point_restore_request
SET status = 'rejected',
    restored_points = NULL,
    review_note = 'Demo request closed so the restore-request flow can be tested again.',
    reviewed_by_staff_id = '0199a001-0000-7000-8000-000000000003',
    reviewed_at = clock_timestamp()
WHERE restore_request_id = '0199a007-0000-7000-8000-000000000008'
  AND requester_user_id = '0199a001-0000-7000-8000-000000000001'
  AND status = 'pending';
