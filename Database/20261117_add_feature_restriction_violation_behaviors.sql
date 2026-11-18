-- ============================================================================
-- Community Emergency Support and Safety Alert System
-- Script: 20261117_add_feature_restriction_violation_behaviors.sql
-- Purpose:
--   Add violation behaviors that are still missing from the current catalog and
--   seed one balanced active penalty for each behavior.
--
-- Missing cases covered:
--   1. A Supporter repeatedly advertises availability but does not respond.
--   2. A Customer deliberately obstructs an active rescue operation.
--   3. A user deliberately evades an active restriction or suspension.
--   4. A user repeatedly posts inaccurate community safety information where
--      malicious intent has not been established.
--
-- Notes:
--   - Feature restrictions are enforced by application policy, not stored in
--     these tables. This script only seeds behaviors and point/suspension
--     consequences.
--   - Historical penalties remain immutable. If an active penalty differs from
--     the desired seed, it is deactivated and a new active version is inserted.
--   - The script is idempotent and may be run more than once.
--
-- Prerequisites:
--   - violation_behavior has target_actor_type, created_at and updated_at.
--   - penalty has support_point_deduction and is_permanent_suspension.
--   - ux_penalty_one_active_per_behavior is a partial unique index using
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
VALUES
    (
        'SUPPORTER_FALSE_AVAILABILITY',
        'False Availability or Repeated No Response',
        'Repeatedly remaining available for rescue assignments while failing to respond to dispatch requests within the required response window without a valid reason.',
        'medium',
        true,
        'SUPPORTER',
        clock_timestamp(),
        clock_timestamp()
    ),
    (
        'CUSTOMER_RESCUE_OBSTRUCTION',
        'Deliberate Rescue Obstruction or Non-cooperation',
        'Intentionally obstructing an active rescue operation by refusing necessary cooperation, providing disruptive instructions, preventing responders from assisting, or otherwise interfering after requesting emergency support.',
        'high',
        true,
        'CUSTOMER',
        clock_timestamp(),
        clock_timestamp()
    ),
    (
        'GENERAL_RESTRICTION_EVASION',
        'Restriction or Suspension Evasion',
        'Deliberately bypassing an active feature restriction or account suspension through alternate accounts, identity misuse, account sharing, or other circumvention methods.',
        'critical',
        true,
        'GENERAL',
        clock_timestamp(),
        clock_timestamp()
    ),
    (
        'GENERAL_REPEATED_INACCURATE_COMMUNITY_CONTENT',
        'Repeated Inaccurate Community Safety Information',
        'Repeatedly publishing materially inaccurate checkpoint, dangerous-route, danger-zone, or other community safety information after warnings, where deliberate fabrication has not been established.',
        'medium',
        true,
        'GENERAL',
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

CREATE TEMPORARY TABLE missing_behavior_penalty_seed (
    behavior_code varchar(100) PRIMARY KEY,
    penalty_name varchar(150) NOT NULL,
    credibility_deduction integer NOT NULL,
    support_point_deduction integer NOT NULL,
    suspension_minutes integer NOT NULL,
    is_permanent_suspension boolean NOT NULL
) ON COMMIT DROP;

INSERT INTO missing_behavior_penalty_seed (
    behavior_code,
    penalty_name,
    credibility_deduction,
    support_point_deduction,
    suspension_minutes,
    is_permanent_suspension
)
VALUES
    (
        'SUPPORTER_FALSE_AVAILABILITY',
        'False Availability Penalty (-10 credibility, -10 Support Points)',
        10,
        10,
        0,
        false
    ),
    (
        'CUSTOMER_RESCUE_OBSTRUCTION',
        'Rescue Obstruction Penalty (-30 credibility, 24-hour suspension)',
        30,
        0,
        1440,
        false
    ),
    (
        'GENERAL_RESTRICTION_EVASION',
        'Restriction Evasion Penalty (-50 credibility, 14-day suspension)',
        50,
        0,
        20160,
        false
    ),
    (
        'GENERAL_REPEATED_INACCURATE_COMMUNITY_CONTENT',
        'Repeated Inaccurate Content Penalty (-15 credibility)',
        15,
        0,
        0,
        false
    );

DO $$
DECLARE
    v_staff_id uuid;
BEGIN
    -- Prefer an active Administrator as the seed owner, then any active staff,
    -- and finally any existing staff account so the script remains portable.
    SELECT staff_id
    INTO v_staff_id
    FROM staff
    ORDER BY
        CASE
            WHEN position = 'Administrator' AND status = 'active' THEN 0
            WHEN status = 'active' THEN 1
            ELSE 2
        END,
        created_at,
        staff_id
    LIMIT 1;

    IF v_staff_id IS NULL THEN
        RAISE EXCEPTION
            'Cannot seed missing violation penalties because no staff account exists.';
    END IF;

    IF EXISTS (
        SELECT 1
        FROM missing_behavior_penalty_seed AS seed
        LEFT JOIN violation_behavior AS behavior
          ON behavior.behavior_code = seed.behavior_code
        WHERE behavior.behavior_id IS NULL
    ) THEN
        RAISE EXCEPTION
            'At least one required violation behavior was not created.';
    END IF;

    IF EXISTS (
        SELECT 1
        FROM missing_behavior_penalty_seed AS seed
        JOIN violation_behavior AS behavior
          ON behavior.behavior_code = seed.behavior_code
        WHERE seed.support_point_deduction > 0
          AND behavior.target_actor_type <> 'SUPPORTER'
    ) THEN
        RAISE EXCEPTION
            'Only SUPPORTER-specific seed penalties may deduct Support Points.';
    END IF;

    -- Preserve historical definitions. Deactivate only a currently active
    -- version whose configuration differs from the desired seed.
    UPDATE penalty AS current_penalty
    SET is_active = false,
        updated_at = clock_timestamp()
    FROM violation_behavior AS behavior
    JOIN missing_behavior_penalty_seed AS seed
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
    FROM missing_behavior_penalty_seed AS seed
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

-- Verification query: should return four rows, each with exactly one active
-- penalty and values matching the desired seed.
SELECT
    behavior.behavior_code,
    behavior.behavior_name,
    behavior.target_actor_type,
    behavior.severity,
    penalty.penalty_name,
    penalty.credibility_deduction,
    penalty.support_point_deduction,
    penalty.suspension_minutes,
    penalty.is_permanent_suspension,
    penalty.is_active
FROM violation_behavior AS behavior
JOIN penalty
  ON penalty.behavior_id = behavior.behavior_id
 AND penalty.is_active = true
WHERE behavior.behavior_code IN (
    'SUPPORTER_FALSE_AVAILABILITY',
    'CUSTOMER_RESCUE_OBSTRUCTION',
    'GENERAL_RESTRICTION_EVASION',
    'GENERAL_REPEATED_INACCURATE_COMMUNITY_CONTENT'
)
ORDER BY behavior.behavior_code;
