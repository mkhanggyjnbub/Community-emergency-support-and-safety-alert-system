-- ============================================================================
-- Community Emergency Support and Safety Alert System
-- Script: 20261105_rebalance_credibility_penalties.sql
-- Purpose: Normalize every active credibility penalty against the current
--          check-in recovery schedule:
--            day 7  = +8 points
--            day 14 = +9 points (17 cumulative)
--            day 21 and later = +10 points per completed 7-day cycle
--
-- Approximate uninterrupted recovery time from each deduction:
--    8 pts ->  7 days       15 pts -> 14 days       20 pts -> 21 days
--   30 pts -> 28 days       40 pts -> 35 days       50 pts -> 42 days
--   60 pts -> 49 days      100 pts -> 77 days
--
-- Prerequisites:
--   1. 20261103_complete_credibility_enforcement_and_check_in.sql
--   2. 20261105_add_missing_violation_behaviors_and_penalties.sql
-- ============================================================================

BEGIN;

CREATE TEMPORARY TABLE penalty_balance_seed (
    behavior_code varchar(100) PRIMARY KEY,
    penalty_name varchar(200) NOT NULL,
    credibility_deduction integer NOT NULL,
    suspension_minutes integer NOT NULL,
    is_permanent_suspension boolean NOT NULL
) ON COMMIT DROP;

INSERT INTO penalty_balance_seed (
    behavior_code,
    penalty_name,
    credibility_deduction,
    suspension_minutes,
    is_permanent_suspension
)
VALUES
    -- Customer violations
    ('CUSTOMER_FAKE_SOS',
     'False SOS Penalty (-50 pts, 7-day suspension)',
     50, 10080, false),
    ('CUSTOMER_MISLEADING_INFO',
     'Misleading Info Penalty (-30 pts, 24-hour suspension)',
     30, 1440, false),
    ('CUSTOMER_HARASSMENT',
     'Harassment Penalty (-30 pts, 3-day suspension)',
     30, 4320, false),
    ('CUSTOMER_UNREASONABLE_CANCEL',
     'Unjustified Cancellation Penalty (-15 pts, 2-hour suspension)',
     15, 120, false),
    ('CUSTOMER_SPAM_SOS',
     'SOS Spamming Penalty (-15 pts, 6-hour suspension)',
     15, 360, false),
    ('CUSTOMER_NO_CONFIRM',
     'Unconfirmed Rescue Warning (-8 pts)',
     8, 0, false),

    -- Supporter violations
    ('SUPPORTER_MONEY_EXTORTION',
     'Extortion Penalty (-100 pts, 30-day suspension / revocation review)',
     100, 43200, false),
    ('SUPPORTER_ABANDON_MISSION',
     'Mission Abandonment Penalty (-60 pts, 14-day suspension)',
     60, 20160, false),
    ('SUPPORTER_PRIVACY_BREACH',
     'Privacy Breach Penalty (-40 pts, 7-day suspension)',
     40, 10080, false),
    ('SUPPORTER_FRAUDULENT_REPORT',
     'Fraudulent Rescue Completion Penalty (-30 pts, 7-day suspension)',
     30, 10080, false),
    ('SUPPORTER_UNREASONABLE_CANCEL',
     'Sudden Mission Cancellation Penalty (-20 pts, 12-hour suspension)',
     20, 720, false),
    ('SUPPORTER_UNREPORTED_DELAY',
     'Unreported Route Delay Warning (-8 pts)',
     8, 0, false),
    ('SUPPORTER_UNSAFE_RESCUE_CONDUCT',
     'Unsafe Rescue Conduct Penalty (-60 pts, 14-day suspension)',
     60, 20160, false),

    -- General platform and security violations
    ('GENERAL_IDENTITY_FRAUD',
     'eKYC Identity Fraud Penalty (-100 pts, permanent suspension)',
     100, 0, true),
    ('GENERAL_SCORE_MANIPULATION',
     'Score Gaming Penalty (-50 pts, 14-day suspension)',
     50, 20160, false),
    ('GENERAL_INAPPROPRIATE_CONTENT',
     'Inappropriate Media Penalty (-20 pts, 3-day suspension)',
     20, 4320, false),
    ('GENERAL_FALSE_MAP_INFORMATION',
     'False Map Information Penalty (-30 pts, 3-day suspension)',
     30, 4320, false),
    ('GENERAL_ABUSIVE_COMMUNICATION',
     'Abusive Communication Penalty (-30 pts, 3-day suspension)',
     30, 4320, false),
    ('GENERAL_SPAM_OR_SCAM_CONTENT',
     'Spam or Scam Content Penalty (-15 pts, 24-hour suspension)',
     15, 1440, false),
    ('GENERAL_MALICIOUS_REPORTING',
     'Malicious Reporting Penalty (-30 pts, 7-day suspension)',
     30, 10080, false),
    ('GENERAL_EVIDENCE_FABRICATION',
     'Evidence Fabrication Penalty (-60 pts, 14-day suspension)',
     60, 20160, false),
    ('GENERAL_PRIVACY_LOCATION_ABUSE',
     'Privacy and Location Abuse Penalty (-40 pts, 7-day suspension)',
     40, 10080, false);

DO $$
BEGIN
    IF EXISTS (
        SELECT 1
        FROM penalty_balance_seed AS seed
        LEFT JOIN violation_behavior AS behavior
          ON behavior.behavior_code = seed.behavior_code
        WHERE behavior.behavior_id IS NULL
    ) THEN
        RAISE EXCEPTION
            'At least one required violation behavior is missing. Run the prerequisite seed scripts first.';
    END IF;

    IF EXISTS (
        SELECT 1
        FROM penalty_balance_seed AS seed
        JOIN violation_behavior AS behavior
          ON behavior.behavior_code = seed.behavior_code
        LEFT JOIN penalty AS active_penalty
          ON active_penalty.behavior_id = behavior.behavior_id
         AND active_penalty.is_active = true
        GROUP BY seed.behavior_code
        HAVING count(active_penalty.penalty_id) <> 1
    ) THEN
        RAISE EXCEPTION
            'Every seeded behavior must have exactly one active penalty before rebalancing.';
    END IF;
END $$;

UPDATE penalty AS active_penalty
SET penalty_name = seed.penalty_name,
    credibility_deduction = seed.credibility_deduction,
    suspension_minutes = seed.suspension_minutes,
    is_permanent_suspension = seed.is_permanent_suspension,
    updated_at = clock_timestamp()
FROM violation_behavior AS behavior
JOIN penalty_balance_seed AS seed
  ON seed.behavior_code = behavior.behavior_code
WHERE active_penalty.behavior_id = behavior.behavior_id
  AND active_penalty.is_active = true;

COMMIT;

-- Verification query. It should return 22 rows and no mismatches.
-- SELECT
--     behavior.behavior_code,
--     behavior.severity,
--     active_penalty.penalty_name,
--     active_penalty.credibility_deduction,
--     active_penalty.suspension_minutes,
--     active_penalty.is_permanent_suspension
-- FROM violation_behavior AS behavior
-- JOIN penalty AS active_penalty
--   ON active_penalty.behavior_id = behavior.behavior_id
--  AND active_penalty.is_active = true
-- WHERE behavior.behavior_code IN (
--     'CUSTOMER_FAKE_SOS',
--     'CUSTOMER_MISLEADING_INFO',
--     'CUSTOMER_HARASSMENT',
--     'CUSTOMER_UNREASONABLE_CANCEL',
--     'CUSTOMER_SPAM_SOS',
--     'CUSTOMER_NO_CONFIRM',
--     'SUPPORTER_MONEY_EXTORTION',
--     'SUPPORTER_ABANDON_MISSION',
--     'SUPPORTER_PRIVACY_BREACH',
--     'SUPPORTER_FRAUDULENT_REPORT',
--     'SUPPORTER_UNREASONABLE_CANCEL',
--     'SUPPORTER_UNREPORTED_DELAY',
--     'SUPPORTER_UNSAFE_RESCUE_CONDUCT',
--     'GENERAL_IDENTITY_FRAUD',
--     'GENERAL_SCORE_MANIPULATION',
--     'GENERAL_INAPPROPRIATE_CONTENT',
--     'GENERAL_FALSE_MAP_INFORMATION',
--     'GENERAL_ABUSIVE_COMMUNICATION',
--     'GENERAL_SPAM_OR_SCAM_CONTENT',
--     'GENERAL_MALICIOUS_REPORTING',
--     'GENERAL_EVIDENCE_FABRICATION',
--     'GENERAL_PRIVACY_LOCATION_ABUSE'
-- )
-- ORDER BY behavior.behavior_code;
