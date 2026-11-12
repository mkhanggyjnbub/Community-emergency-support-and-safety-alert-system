-- ============================================================================
-- Community Emergency Support and Safety Alert System
-- Script: 20261112_rebalance_supporter_point_penalties.sql
-- Purpose:
--   1. Add the missing Supporter-specific unauthorized delegation behavior.
--   2. Configure Support Point deductions for rescue/performance violations.
--   3. Preserve penalties already referenced by violation_record by deactivating
--      them and inserting a new active version instead of rewriting history.
--
-- Balance reference:
--   A completed rescue contribution currently uses approximately +10 Support
--   Points in the shared demo data. Deductions therefore represent roughly:
--     low      =  5 points (half a contribution)
--     medium   = 10 points (one contribution)
--     high     = 20-30 points (two to three contributions)
--     critical = 30-40 points (three to four contributions)
--
-- Prerequisites:
--   - penalty.support_point_deduction exists.
--   - violation_behavior.target_actor_type exists.
--   - ux_penalty_one_active_per_behavior is a PARTIAL unique index with
--     WHERE is_active = true.
-- ============================================================================

BEGIN;

INSERT INTO violation_behavior (
    behavior_code,
    behavior_name,
    description,
    severity,
    is_active,
    target_actor_type,
    created_at,
    updated_at
)
VALUES (
    'SUPPORTER_UNAUTHORIZED_MISSION_DELEGATION',
    'Unauthorized Rescue Mission Delegation',
    'Allowing an unverified or unauthorized person to perform an assigned rescue mission by using the Supporter account, identity, device, or dispatch information.',
    'high',
    true,
    'SUPPORTER',
    clock_timestamp(),
    clock_timestamp()
)
ON CONFLICT (behavior_code) DO UPDATE
SET behavior_name = EXCLUDED.behavior_name,
    description = EXCLUDED.description,
    severity = EXCLUDED.severity,
    is_active = EXCLUDED.is_active,
    target_actor_type = EXCLUDED.target_actor_type,
    updated_at = clock_timestamp();

CREATE TEMPORARY TABLE supporter_penalty_seed (
    behavior_code varchar(100) PRIMARY KEY,
    penalty_name varchar(150) NOT NULL,
    credibility_deduction integer NOT NULL,
    support_point_deduction integer NOT NULL,
    suspension_minutes integer NOT NULL,
    is_permanent_suspension boolean NOT NULL
) ON COMMIT DROP;

INSERT INTO supporter_penalty_seed (
    behavior_code,
    penalty_name,
    credibility_deduction,
    support_point_deduction,
    suspension_minutes,
    is_permanent_suspension
)
VALUES
    -- Supporter rescue/performance violations.
    ('SUPPORTER_MONEY_EXTORTION',
     'Extortion Penalty (-100 credibility, -40 Support Points, 30-day suspension)',
     100, 40, 43200, false),
    ('SUPPORTER_ABANDON_MISSION',
     'Mission Abandonment Penalty (-60 credibility, -30 Support Points, 14-day suspension)',
     60, 30, 20160, false),
    ('SUPPORTER_PRIVACY_BREACH',
     'Privacy Breach Penalty (-40 credibility, -20 Support Points, 7-day suspension)',
     40, 20, 10080, false),
    ('SUPPORTER_FRAUDULENT_REPORT',
     'Fraudulent Completion Penalty (-30 credibility, -30 Support Points, 7-day suspension)',
     30, 30, 10080, false),
    ('SUPPORTER_UNREASONABLE_CANCEL',
     'Mission Cancellation Penalty (-20 credibility, -10 Support Points, 12-hour suspension)',
     20, 10, 720, false),
    ('SUPPORTER_UNREPORTED_DELAY',
     'Unreported Delay Warning (-8 credibility, -5 Support Points)',
     8, 5, 0, false),
    ('SUPPORTER_UNSAFE_RESCUE_CONDUCT',
     'Unsafe Rescue Penalty (-60 credibility, -30 Support Points, 14-day suspension)',
     60, 30, 20160, false),
    ('SUPPORTER_UNAUTHORIZED_MISSION_DELEGATION',
     'Unauthorized Delegation Penalty (-40 credibility, -20 Support Points, 7-day suspension)',
     40, 20, 10080, false),

    -- General violations that directly undermine Support Point integrity.
    -- The enforcement workflow only applies this deduction when the actual
    -- target account is a Supporter.
    ('GENERAL_IDENTITY_FRAUD',
     'eKYC Identity Fraud Penalty (-100 credibility, -40 Support Points, permanent suspension)',
     100, 40, 0, true),
    ('GENERAL_SCORE_MANIPULATION',
     'Score Gaming Penalty (-50 credibility, -30 Support Points, 14-day suspension)',
     50, 30, 20160, false),
    ('GENERAL_EVIDENCE_FABRICATION',
     'Evidence Fabrication Penalty (-60 credibility, -30 Support Points, 14-day suspension)',
     60, 30, 20160, false);

DO $$
DECLARE
    v_staff_id uuid;
BEGIN
    SELECT staff_id
    INTO v_staff_id
    FROM staff
    ORDER BY staff_id
    LIMIT 1;

    IF v_staff_id IS NULL THEN
        RAISE EXCEPTION
            'Cannot seed Support Point penalties because no staff account exists.';
    END IF;

    IF EXISTS (
        SELECT 1
        FROM supporter_penalty_seed AS seed
        LEFT JOIN violation_behavior AS behavior
          ON behavior.behavior_code = seed.behavior_code
        WHERE behavior.behavior_id IS NULL
    ) THEN
        RAISE EXCEPTION
            'At least one required violation behavior is missing. Run the behavior seed scripts first.';
    END IF;

    IF EXISTS (
        SELECT 1
        FROM supporter_penalty_seed AS seed
        JOIN violation_behavior AS behavior
          ON behavior.behavior_code = seed.behavior_code
        WHERE behavior.target_actor_type NOT IN ('SUPPORTER', 'GENERAL')
    ) THEN
        RAISE EXCEPTION
            'Support Point deductions may only be configured for SUPPORTER or GENERAL behaviors.';
    END IF;

    -- Keep historical penalty definitions immutable. Only deactivate an active
    -- version when it differs from the desired configuration.
    UPDATE penalty AS current_penalty
    SET is_active = false,
        updated_at = clock_timestamp()
    FROM violation_behavior AS behavior
    JOIN supporter_penalty_seed AS seed
      ON seed.behavior_code = behavior.behavior_code
    WHERE current_penalty.behavior_id = behavior.behavior_id
      AND current_penalty.is_active = true
      AND (
          current_penalty.penalty_name IS DISTINCT FROM seed.penalty_name OR
          current_penalty.credibility_deduction IS DISTINCT FROM seed.credibility_deduction OR
          current_penalty.support_point_deduction IS DISTINCT FROM seed.support_point_deduction OR
          current_penalty.suspension_minutes IS DISTINCT FROM seed.suspension_minutes OR
          current_penalty.is_permanent_suspension IS DISTINCT FROM seed.is_permanent_suspension
      );

    INSERT INTO penalty (
        behavior_id,
        penalty_name,
        credibility_deduction,
        support_point_deduction,
        suspension_minutes,
        is_permanent_suspension,
        is_active,
        created_by_staff_id,
        updated_at
    )
    SELECT
        behavior.behavior_id,
        seed.penalty_name,
        seed.credibility_deduction,
        seed.support_point_deduction,
        seed.suspension_minutes,
        seed.is_permanent_suspension,
        true,
        v_staff_id,
        clock_timestamp()
    FROM supporter_penalty_seed AS seed
    JOIN violation_behavior AS behavior
      ON behavior.behavior_code = seed.behavior_code
    WHERE NOT EXISTS (
        SELECT 1
        FROM penalty AS active_penalty
        WHERE active_penalty.behavior_id = behavior.behavior_id
          AND active_penalty.is_active = true
    );
END $$;

COMMIT;

-- Verification query: should return 11 rows, all with one active penalty and
-- a positive Support Point deduction.
SELECT
    behavior.behavior_code,
    behavior.target_actor_type,
    behavior.severity,
    active_penalty.penalty_name,
    active_penalty.credibility_deduction,
    active_penalty.support_point_deduction,
    active_penalty.suspension_minutes,
    active_penalty.is_permanent_suspension
FROM violation_behavior AS behavior
JOIN penalty AS active_penalty
  ON active_penalty.behavior_id = behavior.behavior_id
 AND active_penalty.is_active = true
WHERE behavior.behavior_code IN (
    'SUPPORTER_MONEY_EXTORTION',
    'SUPPORTER_ABANDON_MISSION',
    'SUPPORTER_PRIVACY_BREACH',
    'SUPPORTER_FRAUDULENT_REPORT',
    'SUPPORTER_UNREASONABLE_CANCEL',
    'SUPPORTER_UNREPORTED_DELAY',
    'SUPPORTER_UNSAFE_RESCUE_CONDUCT',
    'SUPPORTER_UNAUTHORIZED_MISSION_DELEGATION',
    'GENERAL_IDENTITY_FRAUD',
    'GENERAL_SCORE_MANIPULATION',
    'GENERAL_EVIDENCE_FABRICATION'
)
ORDER BY behavior.behavior_code;
