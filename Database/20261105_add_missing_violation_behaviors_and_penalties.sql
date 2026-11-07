-- ============================================================================
-- Community Emergency Support and Safety Alert System
-- Script: 20261105_add_missing_violation_behaviors_and_penalties.sql
-- Purpose: Add report-driven violation behaviors that are not covered by the
--          original SOS/rescue-focused catalog and create one active default
--          penalty for each behavior.
-- Prerequisite: Run 20261103_complete_credibility_enforcement_and_check_in.sql
--               first so penalty constraints and the one-active-penalty index
--               are available.
-- ============================================================================

BEGIN;

INSERT INTO violation_behavior (
    behavior_code,
    behavior_name,
    description,
    severity,
    is_active
)
VALUES
    (
        'GENERAL_FALSE_MAP_INFORMATION',
        'False or Dangerous Map Information',
        'Intentionally creating or editing a checkpoint, dangerous route, or danger zone with false, fabricated, or dangerously misleading safety information.',
        'high',
        true
    ),
    (
        'GENERAL_ABUSIVE_COMMUNICATION',
        'Abusive, Threatening, or Hateful Communication',
        'Using abusive, threatening, hateful, discriminatory, or targeted harassing language in comments or other community-facing communication outside an active rescue workflow.',
        'high',
        true
    ),
    (
        'GENERAL_SPAM_OR_SCAM_CONTENT',
        'Spam, Advertising, or Scam Content',
        'Repeatedly publishing unsolicited advertising, deceptive promotions, phishing links, scam content, or irrelevant messages through community features.',
        'medium',
        true
    ),
    (
        'GENERAL_MALICIOUS_REPORTING',
        'Malicious or Repeated False Reporting',
        'Knowingly submitting false, fabricated, coordinated, or abusive reports to harass another person, remove legitimate content, or cause an improper credibility penalty.',
        'high',
        true
    ),
    (
        'GENERAL_EVIDENCE_FABRICATION',
        'Fabricated or Manipulated Emergency Evidence',
        'Creating, altering, misrepresenting, or attaching fabricated evidence in order to deceive emergency responders, reviewers, or other system users.',
        'critical',
        true
    ),
    (
        'GENERAL_PRIVACY_LOCATION_ABUSE',
        'Unauthorized Privacy or Location Disclosure',
        'Disclosing, tracking, publishing, or misusing another person''s private location, personal information, Safety Circle data, or protected emergency evidence without authorization.',
        'high',
        true
    ),
    (
        'SUPPORTER_UNSAFE_RESCUE_CONDUCT',
        'Unsafe or Grossly Negligent Rescue Conduct',
        'Engaging in reckless, dangerous, or grossly negligent conduct during a rescue activity that places the victim, bystanders, or other responders at risk.',
        'critical',
        true
    )
ON CONFLICT (behavior_code) DO UPDATE
SET behavior_name = EXCLUDED.behavior_name,
    description = EXCLUDED.description,
    severity = EXCLUDED.severity,
    is_active = EXCLUDED.is_active;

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
            'Cannot seed violation penalties because no staff account exists.';
    END IF;

    IF EXISTS (
        SELECT 1
        FROM penalty AS p
        JOIN violation_behavior AS b ON b.behavior_id = p.behavior_id
        WHERE p.is_active = true
          AND b.behavior_code IN (
              'GENERAL_FALSE_MAP_INFORMATION',
              'GENERAL_ABUSIVE_COMMUNICATION',
              'GENERAL_SPAM_OR_SCAM_CONTENT',
              'GENERAL_MALICIOUS_REPORTING',
              'GENERAL_EVIDENCE_FABRICATION',
              'GENERAL_PRIVACY_LOCATION_ABUSE',
              'SUPPORTER_UNSAFE_RESCUE_CONDUCT'
          )
        GROUP BY p.behavior_id
        HAVING count(*) > 1
    ) THEN
        RAISE EXCEPTION
            'At least one new behavior has multiple active penalties. Resolve duplicate active penalties before rerunning this script.';
    END IF;

    WITH penalty_seed (
        behavior_code,
        penalty_name,
        credibility_deduction,
        suspension_minutes
    ) AS (
        VALUES
            ('GENERAL_FALSE_MAP_INFORMATION',
             'False Map Information Penalty (-30 pts, 3-day suspension)',
             30, 4320),
            ('GENERAL_ABUSIVE_COMMUNICATION',
             'Abusive Communication Penalty (-30 pts, 3-day suspension)',
             30, 4320),
            ('GENERAL_SPAM_OR_SCAM_CONTENT',
             'Spam or Scam Content Penalty (-15 pts, 24-hour suspension)',
             15, 1440),
            ('GENERAL_MALICIOUS_REPORTING',
             'Malicious Reporting Penalty (-30 pts, 7-day suspension)',
             30, 10080),
            ('GENERAL_EVIDENCE_FABRICATION',
             'Evidence Fabrication Penalty (-60 pts, 14-day suspension)',
             60, 20160),
            ('GENERAL_PRIVACY_LOCATION_ABUSE',
             'Privacy and Location Abuse Penalty (-40 pts, 7-day suspension)',
             40, 10080),
            ('SUPPORTER_UNSAFE_RESCUE_CONDUCT',
             'Unsafe Rescue Conduct Penalty (-60 pts, 14-day suspension)',
             60, 20160)
    )
    UPDATE penalty AS p
    SET penalty_name = seed.penalty_name,
        credibility_deduction = seed.credibility_deduction,
        suspension_minutes = seed.suspension_minutes,
        is_permanent_suspension = false,
        updated_at = clock_timestamp()
    FROM violation_behavior AS b
    JOIN penalty_seed AS seed
      ON seed.behavior_code = b.behavior_code
    WHERE p.behavior_id = b.behavior_id
      AND p.is_active = true;

    WITH penalty_seed (
        behavior_code,
        penalty_name,
        credibility_deduction,
        suspension_minutes
    ) AS (
        VALUES
            ('GENERAL_FALSE_MAP_INFORMATION',
             'False Map Information Penalty (-30 pts, 3-day suspension)',
             30, 4320),
            ('GENERAL_ABUSIVE_COMMUNICATION',
             'Abusive Communication Penalty (-30 pts, 3-day suspension)',
             30, 4320),
            ('GENERAL_SPAM_OR_SCAM_CONTENT',
             'Spam or Scam Content Penalty (-15 pts, 24-hour suspension)',
             15, 1440),
            ('GENERAL_MALICIOUS_REPORTING',
             'Malicious Reporting Penalty (-30 pts, 7-day suspension)',
             30, 10080),
            ('GENERAL_EVIDENCE_FABRICATION',
             'Evidence Fabrication Penalty (-60 pts, 14-day suspension)',
             60, 20160),
            ('GENERAL_PRIVACY_LOCATION_ABUSE',
             'Privacy and Location Abuse Penalty (-40 pts, 7-day suspension)',
             40, 10080),
            ('SUPPORTER_UNSAFE_RESCUE_CONDUCT',
             'Unsafe Rescue Conduct Penalty (-60 pts, 14-day suspension)',
             60, 20160)
    )
    INSERT INTO penalty (
        behavior_id,
        penalty_name,
        credibility_deduction,
        suspension_minutes,
        is_permanent_suspension,
        is_active,
        created_by_staff_id
    )
    SELECT
        b.behavior_id,
        seed.penalty_name,
        seed.credibility_deduction,
        seed.suspension_minutes,
        false,
        true,
        v_staff_id
    FROM penalty_seed AS seed
    JOIN violation_behavior AS b
      ON b.behavior_code = seed.behavior_code
    WHERE NOT EXISTS (
        SELECT 1
        FROM penalty AS active_penalty
        WHERE active_penalty.behavior_id = b.behavior_id
          AND active_penalty.is_active = true
    );
END $$;

COMMIT;

-- Optional verification query:
-- SELECT
--     b.behavior_code,
--     b.severity,
--     p.penalty_name,
--     p.credibility_deduction,
--     p.suspension_minutes,
--     p.is_active
-- FROM violation_behavior AS b
-- JOIN penalty AS p ON p.behavior_id = b.behavior_id
-- WHERE b.behavior_code IN (
--     'GENERAL_FALSE_MAP_INFORMATION',
--     'GENERAL_ABUSIVE_COMMUNICATION',
--     'GENERAL_SPAM_OR_SCAM_CONTENT',
--     'GENERAL_MALICIOUS_REPORTING',
--     'GENERAL_EVIDENCE_FABRICATION',
--     'GENERAL_PRIVACY_LOCATION_ABUSE',
--     'SUPPORTER_UNSAFE_RESCUE_CONDUCT'
-- )
-- ORDER BY b.behavior_code, p.is_active DESC;
