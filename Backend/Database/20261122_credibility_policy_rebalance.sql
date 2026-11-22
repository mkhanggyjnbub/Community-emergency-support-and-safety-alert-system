BEGIN;

-- Rebalance access progressively across all credibility bands. Essential safety
-- actions are intentionally absent because they must always remain available.
WITH administrator AS (
    SELECT staff_id
    FROM staff
    WHERE status = 'active' AND position = 'Administrator'
    ORDER BY created_at, staff_id
    LIMIT 1
), seed(action_code, level_name, min_score, max_score, access_type, max_usage, window_minutes, description) AS (
    VALUES
      ('COMMENT_CREATE','Good',80,89,'LIMIT',20,1440,'Twenty comments per rolling 24 hours.'),
      ('CHECKPOINT_CREATE','Good',80,89,'LIMIT_REVIEW',5,1440,'Five reviewed checkpoint submissions per rolling 24 hours.'),
      ('CHECKPOINT_UPDATE','Good',80,89,'REVIEW',NULL,NULL,'Checkpoint updates require moderator review.'),
      ('CHECKPOINT_DELETE','Good',80,89,'REVIEW',NULL,NULL,'Checkpoint deletions require moderator review.'),
      ('DANGEROUS_ROUTE_CREATE','Good',80,89,'LIMIT_REVIEW',3,1440,'Three reviewed dangerous-route submissions per rolling 24 hours.'),
      ('DANGEROUS_ROUTE_UPDATE','Good',80,89,'REVIEW',NULL,NULL,'Dangerous-route updates require moderator review.'),
      ('DANGEROUS_ROUTE_DELETE','Good',80,89,'REVIEW',NULL,NULL,'Dangerous-route deletions require moderator review.'),
      ('REPORT_CREATE','Good',80,89,'LIMIT',10,1440,'Ten reports per rolling 24 hours.'),
      ('COMMENT_CREATE','Warning',50,79,'LIMIT',10,1440,'Ten comments per rolling 24 hours.'),
      ('CHECKPOINT_CREATE','Warning',50,79,'LIMIT_REVIEW',3,1440,'Three reviewed checkpoint submissions per rolling 24 hours.'),
      ('CHECKPOINT_UPDATE','Warning',50,79,'REVIEW',NULL,NULL,'Checkpoint updates require moderator review.'),
      ('CHECKPOINT_DELETE','Warning',50,79,'REVIEW',NULL,NULL,'Checkpoint deletions require moderator review.'),
      ('DANGEROUS_ROUTE_CREATE','Warning',50,79,'LIMIT_REVIEW',2,1440,'Two reviewed dangerous-route submissions per rolling 24 hours.'),
      ('DANGEROUS_ROUTE_UPDATE','Warning',50,79,'REVIEW',NULL,NULL,'Dangerous-route updates require moderator review.'),
      ('DANGEROUS_ROUTE_DELETE','Warning',50,79,'REVIEW',NULL,NULL,'Dangerous-route deletions require moderator review.'),
      ('REPORT_CREATE','Warning',50,79,'LIMIT_REVIEW',5,1440,'Five reviewed reports per rolling 24 hours.'),
      ('COMMENT_CREATE','Restricted',20,49,'LIMIT',5,1440,'Five comments per rolling 24 hours.'),
      ('CHECKPOINT_CREATE','Restricted',20,49,'LIMIT_REVIEW',2,1440,'Two reviewed checkpoint submissions per rolling 24 hours.'),
      ('CHECKPOINT_UPDATE','Restricted',20,49,'REVIEW',NULL,NULL,'Checkpoint updates require moderator review.'),
      ('CHECKPOINT_DELETE','Restricted',20,49,'REVIEW',NULL,NULL,'Checkpoint deletions require moderator review.'),
      ('DANGEROUS_ROUTE_CREATE','Restricted',20,49,'LIMIT_REVIEW',1,1440,'One reviewed dangerous-route submission per rolling 24 hours.'),
      ('DANGEROUS_ROUTE_UPDATE','Restricted',20,49,'REVIEW',NULL,NULL,'Dangerous-route updates require moderator review.'),
      ('DANGEROUS_ROUTE_DELETE','Restricted',20,49,'REVIEW',NULL,NULL,'Dangerous-route deletions require moderator review.'),
      ('REPORT_CREATE','Restricted',20,49,'LIMIT_REVIEW',3,1440,'Three reviewed reports per rolling 24 hours.'),
      ('SUPPORTER_REGISTER','Restricted',20,49,'BLOCK',NULL,NULL,'Supporter registration is unavailable below 50.'),
      ('SUPPORTER_READY','Restricted',20,49,'BLOCK',NULL,NULL,'Ready status is unavailable below 50.'),
      ('RESCUE_ACCEPT','Restricted',20,49,'BLOCK',NULL,NULL,'New rescue acceptance is unavailable below 50.'),
      ('COMMENT_CREATE','Critical',0,19,'BLOCK',NULL,NULL,'Comment creation is unavailable below 20.'),
      ('CHECKPOINT_CREATE','Critical',0,19,'BLOCK',NULL,NULL,'Checkpoint creation is unavailable below 20.'),
      ('CHECKPOINT_UPDATE','Critical',0,19,'BLOCK',NULL,NULL,'Checkpoint updates are unavailable below 20.'),
      ('CHECKPOINT_DELETE','Critical',0,19,'BLOCK',NULL,NULL,'Checkpoint deletion is unavailable below 20.'),
      ('DANGEROUS_ROUTE_CREATE','Critical',0,19,'BLOCK',NULL,NULL,'Dangerous-route creation is unavailable below 20.'),
      ('DANGEROUS_ROUTE_UPDATE','Critical',0,19,'BLOCK',NULL,NULL,'Dangerous-route updates are unavailable below 20.'),
      ('DANGEROUS_ROUTE_DELETE','Critical',0,19,'BLOCK',NULL,NULL,'Dangerous-route deletion is unavailable below 20.'),
      ('REPORT_CREATE','Critical',0,19,'LIMIT_REVIEW',2,1440,'Two reviewed reports per rolling 24 hours.'),
      ('SUPPORTER_REGISTER','Critical',0,19,'BLOCK',NULL,NULL,'Supporter registration is unavailable below 50.'),
      ('SUPPORTER_READY','Critical',0,19,'BLOCK',NULL,NULL,'Ready status is unavailable below 50.'),
      ('RESCUE_ACCEPT','Critical',0,19,'BLOCK',NULL,NULL,'New rescue acceptance is unavailable below 50.')
)
INSERT INTO credibility_restriction_rule(
    restriction_rule_id, restriction_name, min_score, max_score, action_code, access_type,
    max_usage, window_minutes, description, is_active, effective_from, created_at,
    updated_by_staff_id, updated_at, version)
SELECT uuidv7(), seed.action_code || ' - ' || seed.level_name, seed.min_score, seed.max_score,
       seed.action_code, seed.access_type, seed.max_usage, seed.window_minutes, seed.description,
       true, clock_timestamp(), clock_timestamp(), administrator.staff_id, clock_timestamp(), 1
FROM seed CROSS JOIN administrator
ON CONFLICT (action_code, min_score, max_score) DO UPDATE SET
    restriction_name = EXCLUDED.restriction_name,
    access_type = EXCLUDED.access_type,
    max_usage = EXCLUDED.max_usage,
    window_minutes = EXCLUDED.window_minutes,
    description = EXCLUDED.description,
    is_active = true,
    effective_from = clock_timestamp(),
    updated_by_staff_id = EXCLUDED.updated_by_staff_id,
    updated_at = clock_timestamp(),
    version = credibility_restriction_rule.version + 1;

-- Comment editing is not a product capability. Retire stale rules so the
-- access-status response does not advertise a feature that users cannot use.
UPDATE credibility_restriction_rule
SET is_active = false,
    updated_at = clock_timestamp(),
    version = version + 1
WHERE action_code = 'COMMENT_UPDATE' AND is_active = true;

-- Active penalties only are changed. Violation records retain their applied
-- deduction snapshots, so historical enforcement remains auditable.
WITH proposed(behavior_code, credibility_deduction) AS (
    VALUES
      ('CUSTOMER_NO_CONFIRM',3),
      ('SUPPORTER_UNREPORTED_DELAY',5),
      ('CUSTOMER_UNREASONABLE_CANCEL',8),
      ('SUPPORTER_FALSE_AVAILABILITY',8),
      ('GENERAL_INAPPROPRIATE_CONTENT',10),
      ('GENERAL_REPEATED_INACCURATE_COMMUNITY_CONTENT',10),
      ('CUSTOMER_SPAM_SOS',12),
      ('GENERAL_SPAM_OR_SCAM_CONTENT',12),
      ('SUPPORTER_UNREASONABLE_CANCEL',12),
      ('CUSTOMER_HARASSMENT',15),
      ('GENERAL_ABUSIVE_COMMUNICATION',15),
      ('CUSTOMER_MISLEADING_INFO',18),
      ('GENERAL_MALICIOUS_REPORTING',18),
      ('GENERAL_FALSE_MAP_INFORMATION',20),
      ('SUPPORTER_FRAUDULENT_REPORT',20),
      ('CUSTOMER_RESCUE_OBSTRUCTION',20),
      ('SUPPORTER_PRIVACY_BREACH',22),
      ('GENERAL_PRIVACY_LOCATION_ABUSE',22),
      ('SUPPORTER_UNAUTHORIZED_MISSION_DELEGATION',22),
      ('GENERAL_SCORE_MANIPULATION',25),
      ('CUSTOMER_FAKE_SOS',30),
      ('SUPPORTER_ABANDON_MISSION',30),
      ('GENERAL_EVIDENCE_FABRICATION',30),
      ('GENERAL_RESTRICTION_EVASION',30),
      ('SUPPORTER_UNSAFE_RESCUE_CONDUCT',35),
      ('SUPPORTER_MONEY_EXTORTION',40),
      ('GENERAL_IDENTITY_FRAUD',40)
)
UPDATE penalty AS p
SET credibility_deduction = proposed.credibility_deduction,
    penalty_name = left(b.behavior_name, 142) || ' penalty',
    suspension_minutes = CASE WHEN proposed.behavior_code = 'CUSTOMER_FAKE_SOS' THEN 10080 ELSE p.suspension_minutes END,
    is_permanent_suspension = CASE WHEN proposed.behavior_code = 'CUSTOMER_FAKE_SOS' THEN false ELSE p.is_permanent_suspension END,
    updated_at = clock_timestamp()
FROM violation_behavior AS b
JOIN proposed ON proposed.behavior_code = b.behavior_code
WHERE p.behavior_id = b.behavior_id
  AND p.is_active = true;

-- Remove demo policy data from all user-facing and enforcement queries.
UPDATE penalty AS p
SET is_active = false, updated_at = clock_timestamp()
FROM violation_behavior AS b
WHERE p.behavior_id = b.behavior_id
  AND b.behavior_code = 'DEMO_FALSE_REPORT'
  AND p.is_active = true;

UPDATE violation_behavior
SET is_active = false, updated_at = clock_timestamp()
WHERE behavior_code = 'DEMO_FALSE_REPORT' AND is_active = true;

COMMIT;
