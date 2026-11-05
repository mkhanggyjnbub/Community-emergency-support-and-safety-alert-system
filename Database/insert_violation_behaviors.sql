-- ============================================================================
-- Community Emergency Support and Safety Alert System
-- Script: insert_violation_behaviors.sql
-- Description: Seed violation behaviors and default penalties (English)
-- Database: PostgreSQL (Neon DB)
-- ============================================================================

BEGIN;

-- 1. Insert or Update Violation Behaviors (violation_behavior)
INSERT INTO violation_behavior (behavior_code, behavior_name, description, severity, is_active)
VALUES
    -- ==================== Group 1: Customer / Citizen Violations ====================
    (
        'CUSTOMER_FAKE_SOS',
        'False Emergency SOS / Prank Alert',
        'Intentionally triggering false SOS alerts, prank alarms, or harassing dispatches when no genuine emergency exists, misusing vital community rescue resources.',
        'critical',
        true
    ),
    (
        'CUSTOMER_MISLEADING_INFO',
        'Misleading Incident Information',
        'Deliberately providing false GPS coordinates, inaccurate addresses, or exaggerating incident severity, leading to misallocation of emergency responders.',
        'high',
        true
    ),
    (
        'CUSTOMER_HARASSMENT',
        'Harassment and Abusive Conduct',
        'Using abusive, threatening, or derogatory language, or obstructing volunteers and dispatchers during an active emergency assistance mission.',
        'high',
        true
    ),
    (
        'CUSTOMER_UNREASONABLE_CANCEL',
        'Unjustified Cancellation After Responder Dispatched',
        'Canceling an emergency rescue request without valid justification after responders or volunteers have already mobilized to the scene, without prior notice.',
        'medium',
        true
    ),
    (
        'CUSTOMER_SPAM_SOS',
        'Repeated SOS Spamming',
        'Repeatedly spamming emergency SOS requests in rapid succession without responding to verification calls or messages from dispatchers.',
        'medium',
        true
    ),
    (
        'CUSTOMER_NO_CONFIRM',
        'Failure to Confirm Rescue Completion',
        'Refusing or neglecting to confirm rescue completion on the platform after receiving successful on-site assistance, causing operational dispatch bottlenecks.',
        'low',
        true
    ),

    -- ==================== Group 2: Volunteer / Supporter Violations ====================
    (
        'SUPPORTER_MONEY_EXTORTION',
        'Extortion and Fee Solicitation',
        'Exploiting an emergency situation to solicit money, demand unauthorized fees, or extort victims during voluntary humanitarian rescue operations.',
        'critical',
        true
    ),
    (
        'SUPPORTER_ABANDON_MISSION',
        'Mission Abandonment / Desertion',
        'Accepting an emergency rescue dispatch but deliberately abandoning the mission without reaching the scene or canceling in-app, endangering the victim.',
        'critical',
        true
    ),
    (
        'SUPPORTER_PRIVACY_BREACH',
        'Victim Privacy and Confidentiality Breach',
        'Filming, photographing, or unauthorizedly sharing victims'' personal identities, sensitive images, or private locations on social media or public forums.',
        'high',
        true
    ),
    (
        'SUPPORTER_FRAUDULENT_REPORT',
        'Fraudulent Rescue Completion / Score Gaming',
        'Submitting falsified rescue completion reports or colluding with others to create fake emergencies to fraudulently harvest Support Points or rewards.',
        'high',
        true
    ),
    (
        'SUPPORTER_UNREASONABLE_CANCEL',
        'Sudden Unjustified Mission Cancellation',
        'Accepting an emergency mission and then abruptly canceling after an extensive delay without force majeure, wasting critical golden response time.',
        'medium',
        true
    ),
    (
        'SUPPORTER_UNREPORTED_DELAY',
        'Unreported Severe Dispatch Delay',
        'Experiencing severe route delays after mission acceptance without notifying dispatchers or reporting travel impediments.',
        'low',
        true
    ),

    -- ==================== Group 3: General Platform & Security Violations ====================
    (
        'GENERAL_IDENTITY_FRAUD',
        'Identity Fraud and Falsified eKYC',
        'Submitting forged identity documents or impersonating another individual to bypass eKYC identity verification or register as a Supporter.',
        'critical',
        true
    ),
    (
        'GENERAL_SCORE_MANIPULATION',
        'System Score Manipulation and Collusion',
        'Operating multiple dummy accounts to fabricate rescue interactions and artificially manipulate credibility scores or community rankings.',
        'high',
        true
    ),
    (
        'GENERAL_INAPPROPRIATE_CONTENT',
        'Inappropriate or Explicit Media Content',
        'Uploading graphic, obscene, violent, or irrelevant media files to community incident maps or emergency public boards.',
        'medium',
        true
    )
ON CONFLICT (behavior_code) DO UPDATE
SET behavior_name = EXCLUDED.behavior_name,
    description = EXCLUDED.description,
    severity = EXCLUDED.severity,
    is_active = EXCLUDED.is_active;

-- 2. Insert or Update Corresponding Default Penalties (penalty)
DO $$
DECLARE
    v_staff_id uuid;
BEGIN
    -- Select first available staff ID to attribute penalty creation
    SELECT staff_id INTO v_staff_id FROM staff ORDER BY staff_id LIMIT 1;

    IF v_staff_id IS NOT NULL THEN
        -- Penalty: CUSTOMER_FAKE_SOS
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'False SOS Penalty (-50 pts, 7-day suspension)', 50, 10080, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'CUSTOMER_FAKE_SOS'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);

        -- Penalty: CUSTOMER_MISLEADING_INFO
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'Misleading Info Penalty (-30 pts, 24-hour suspension)', 30, 1440, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'CUSTOMER_MISLEADING_INFO'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);

        -- Penalty: CUSTOMER_HARASSMENT
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'Harassment Penalty (-30 pts, 3-day suspension)', 30, 4320, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'CUSTOMER_HARASSMENT'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);

        -- Penalty: CUSTOMER_UNREASONABLE_CANCEL
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'Unjustified Cancellation Penalty (-15 pts, 2-hour suspension)', 15, 120, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'CUSTOMER_UNREASONABLE_CANCEL'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);

        -- Penalty: CUSTOMER_SPAM_SOS
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'SOS Spamming Penalty (-15 pts, 6-hour suspension)', 15, 360, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'CUSTOMER_SPAM_SOS'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);

        -- Penalty: CUSTOMER_NO_CONFIRM
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'Unconfirmed Rescue Warning (-8 pts)', 8, 0, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'CUSTOMER_NO_CONFIRM'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);

        -- Penalty: SUPPORTER_MONEY_EXTORTION
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'Extortion Penalty (-100 pts, 30-day suspension / revocation)', 100, 43200, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'SUPPORTER_MONEY_EXTORTION'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);

        -- Penalty: SUPPORTER_ABANDON_MISSION
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'Mission Abandonment Penalty (-60 pts, 14-day suspension)', 60, 20160, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'SUPPORTER_ABANDON_MISSION'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);

        -- Penalty: SUPPORTER_PRIVACY_BREACH
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'Privacy Breach Penalty (-40 pts, 7-day suspension)', 40, 10080, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'SUPPORTER_PRIVACY_BREACH'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);

        -- Penalty: SUPPORTER_FRAUDULENT_REPORT
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'Fraudulent Rescue Completion Penalty (-30 pts, 7-day suspension)', 30, 10080, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'SUPPORTER_FRAUDULENT_REPORT'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);

        -- Penalty: SUPPORTER_UNREASONABLE_CANCEL
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'Sudden Mission Cancellation Penalty (-20 pts, 12-hour suspension)', 20, 720, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'SUPPORTER_UNREASONABLE_CANCEL'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);

        -- Penalty: SUPPORTER_UNREPORTED_DELAY
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'Unreported Route Delay Warning (-8 pts)', 8, 0, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'SUPPORTER_UNREPORTED_DELAY'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);

        -- Penalty: GENERAL_IDENTITY_FRAUD
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'eKYC Identity Fraud Penalty (-100 pts, permanent suspension)', 100, 0, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'GENERAL_IDENTITY_FRAUD'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);

        UPDATE penalty AS p
        SET suspension_minutes = 0,
            is_permanent_suspension = true,
            updated_at = clock_timestamp()
        FROM violation_behavior AS b
        WHERE b.behavior_id = p.behavior_id
          AND b.behavior_code = 'GENERAL_IDENTITY_FRAUD';

        -- Penalty: GENERAL_SCORE_MANIPULATION
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'Score Gaming Penalty (-50 pts, 14-day suspension)', 50, 20160, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'GENERAL_SCORE_MANIPULATION'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);

        -- Penalty: GENERAL_INAPPROPRIATE_CONTENT
        INSERT INTO penalty (behavior_id, penalty_name, credibility_deduction, suspension_minutes, is_active, created_by_staff_id)
        SELECT behavior_id, 'Inappropriate Media Penalty (-20 pts, 3-day suspension)', 20, 4320, true, v_staff_id
        FROM violation_behavior WHERE behavior_code = 'GENERAL_INAPPROPRIATE_CONTENT'
        AND NOT EXISTS (SELECT 1 FROM penalty p WHERE p.behavior_id = violation_behavior.behavior_id);
    END IF;
END $$;

COMMIT;
