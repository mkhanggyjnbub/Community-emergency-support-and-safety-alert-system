-- Community Emergency Support and Safety Alert System
-- Sample/demo data for Neon PostgreSQL.
-- Run production_migration.sql first.
-- All records are marked DEMO and use OAuth-only identities; no real passwords/secrets.

BEGIN;

DO $$
DECLARE
    demo_customer uuid := '0199a001-0000-7000-8000-000000000001';
    demo_supporter uuid := '0199a001-0000-7000-8000-000000000002';
    demo_admin uuid := '0199a001-0000-7000-8000-000000000003';
    demo_dispatcher uuid := '0199a001-0000-7000-8000-000000000004';
    demo_circle uuid := '0199a002-0000-7000-8000-000000000001';
    demo_member uuid := '0199a002-0000-7000-8000-000000000002';
    demo_contact uuid := '0199a002-0000-7000-8000-000000000003';
    demo_shortcut uuid := '0199a003-0000-7000-8000-000000000001';
    demo_device uuid := '0199a003-0000-7000-8000-000000000002';
    demo_sos uuid := '0199a003-0000-7000-8000-000000000003';
    demo_rescue uuid := '0199a003-0000-7000-8000-000000000004';
    demo_evidence uuid := '0199a004-0000-7000-8000-000000000001';
    demo_checkpoint uuid := '0199a005-0000-7000-8000-000000000001';
    demo_route uuid := '0199a005-0000-7000-8000-000000000002';
    demo_zone uuid := '0199a005-0000-7000-8000-000000000003';
    demo_comment uuid := '0199a005-0000-7000-8000-000000000004';
    demo_report uuid := '0199a005-0000-7000-8000-000000000005';
    demo_notification uuid := '0199a006-0000-7000-8000-000000000001';
    demo_recipient uuid := '0199a006-0000-7000-8000-000000000002';
    demo_rule uuid := '0199a007-0000-7000-8000-000000000001';
    demo_behavior uuid := '0199a007-0000-7000-8000-000000000002';
    demo_penalty uuid := '0199a007-0000-7000-8000-000000000003';
    demo_violation uuid := '0199a007-0000-7000-8000-000000000004';
    demo_cred_history uuid := '0199a007-0000-7000-8000-000000000005';
    demo_support_history uuid := '0199a007-0000-7000-8000-000000000006';
    demo_ai_chat uuid := '0199a008-0000-7000-8000-000000000001';
    demo_analysis uuid := '0199a008-0000-7000-8000-000000000002';
    demo_activity uuid := '0199a008-0000-7000-8000-000000000003';
    demo_token uuid := '0199a001-0000-7000-8000-000000000005';
    demo_login_device uuid := '0199a001-0000-7000-8000-000000000006';
    demo_ekyc uuid := '0199a001-0000-7000-8000-000000000007';
    demo_restriction uuid := '0199a007-0000-7000-8000-000000000007';
    demo_restore uuid := '0199a007-0000-7000-8000-000000000008';
BEGIN
    INSERT INTO app_user (
        app_user_id, connection_code, user_type, credibility_score, supporter_status,
        email, full_name, status, email_verified_at, google_sub,
        content_template, countdown_seconds, auto_record_evidence,
        notify_contacts, use_contact_settings
    ) VALUES
        (demo_customer, 'DEMO-CUSTOMER-001', 'Customer', 80, NULL,
         'demo.customer@example.test', 'Demo Customer', 'active', clock_timestamp(), 'demo-google-customer-001',
         'I need emergency assistance. Please help me.', 5, true, false, true),
        (demo_supporter, 'DEMO-SUPPORTER-001', 'Supporter', 95, 'active',
         'demo.supporter@example.test', 'Demo Supporter', 'active', clock_timestamp(), 'demo-google-supporter-001',
         'Emergency assistance requested.', 3, true, false, true)
    ON CONFLICT (app_user_id) DO NOTHING;

    INSERT INTO staff (
        staff_id, staff_code, position, must_change_password, email, full_name,
        status, email_verified_at, google_sub
    ) VALUES
        (demo_admin, 'DEMO-ADMIN-001', 'Administrator', false, 'demo.admin@example.test', 'Demo Administrator', 'active', clock_timestamp(), 'demo-google-admin-001'),
        (demo_dispatcher, 'DEMO-DISPATCH-001', 'Dispatcher', false, 'demo.dispatcher@example.test', 'Demo Dispatcher', 'active', clock_timestamp(), 'demo-google-dispatcher-001')
    ON CONFLICT (staff_id) DO NOTHING;

    INSERT INTO auth_token (
        token_id, app_user_id, purpose, token_hash, expires_at, attempt_count
    ) VALUES (
        demo_token, demo_customer, 'email_verification', repeat('a', 64), clock_timestamp() + interval '1 day', 0
    ) ON CONFLICT (token_id) DO NOTHING;

    INSERT INTO login_device (
        login_device_id, app_user_id, device_identifier, device_name, platform,
        refresh_token_hash, last_seen_at, expires_at
    ) VALUES (
        demo_login_device, demo_customer, 'demo-device-001', 'Demo Browser', 'web',
        repeat('b', 64), clock_timestamp(), clock_timestamp() + interval '30 days'
    ) ON CONFLICT (login_device_id) DO NOTHING;

    INSERT INTO ekyc_verification (
        verification_id, app_user_id, provider_reference, status, submitted_at
    ) VALUES (
        demo_ekyc, demo_customer, 'demo-ekyc-reference-001', 'approved', clock_timestamp()
    ) ON CONFLICT (verification_id) DO NOTHING;

    INSERT INTO safety_circle (circle_id, owner_user_id, circle_name)
    VALUES (demo_circle, demo_customer, 'Demo Family Circle')
    ON CONFLICT (circle_id) DO NOTHING;

    INSERT INTO safety_circle_member (
        circle_member_id, circle_id, member_user_id, evocative_name, status,
        location_sharing_consent, invited_at, joined_at
    ) VALUES
        (demo_member, demo_circle, demo_supporter, 'Trusted Helper', 'accepted', true, clock_timestamp(), clock_timestamp())
    ON CONFLICT (circle_member_id) DO NOTHING;

    INSERT INTO contact (
        contact_id, owner_user_id, linked_user_id, contact_name, phone_number,
        email, notify_on_sos, sms_enabled, call_enabled, share_location, priority_order
    ) VALUES (
        demo_contact, demo_customer, demo_supporter, 'Demo Emergency Contact', '+84900000001',
        'demo.contact@example.test', true, true, true, true, 1
    ) ON CONFLICT (contact_id) DO NOTHING;

    INSERT INTO sos_shortcut (
        shortcut_id, user_id, shortcut_name, content_template, countdown_seconds,
        auto_record_evidence, notify_contacts, use_contact_settings, is_enabled
    ) VALUES (
        demo_shortcut, demo_customer, 'Demo SOS Shortcut', 'Demo SOS: I need immediate help.',
        3, true, false, true, true
    ) ON CONFLICT (shortcut_id) DO NOTHING;

    INSERT INTO sos_extension_device (
        extension_device_id, owner_user_id, device_serial, device_name, status
    ) VALUES (
        demo_device, demo_customer, 'DEMO-SOS-DEVICE-001', 'Demo SOS Button', 'paired'
    ) ON CONFLICT (extension_device_id) DO NOTHING;

    INSERT INTO sos_request (
        sos_request_id, requester_user_id, shortcut_id, extension_device_id,
        message_snapshot, settings_snapshot, location, location_captured_at,
        location_accuracy_m, danger_level, status
    ) VALUES (
        demo_sos, demo_customer, demo_shortcut, demo_device,
        'Demo SOS request near the community center.',
        '{"countdown_seconds":3,"auto_record_evidence":true,"notify_contacts":false,"use_contact_settings":true}'::jsonb,
        ST_SetSRID(ST_MakePoint(106.70098, 10.77689), 4326), clock_timestamp(),
        8.50, 'high', 'active'
    ) ON CONFLICT (sos_request_id) DO NOTHING;

    INSERT INTO rescue_request (
        rescue_request_id, sos_request_id, supporter_user_id, dispatcher_staff_id,
        status, responded_at
    ) VALUES (
        demo_rescue, demo_sos, demo_supporter, demo_dispatcher, 'en_route', clock_timestamp()
    ) ON CONFLICT (rescue_request_id) DO NOTHING;

    INSERT INTO evidence (
        evidence_id, owner_user_id, sos_request_id, evidence_group_id,
        evidence_title, description
    ) VALUES (
        demo_evidence, demo_customer, demo_sos, demo_evidence,
        'Demo evidence placeholder',
        'Demo metadata only.'
    ) ON CONFLICT (evidence_id) DO NOTHING;

    INSERT INTO evidence_attachment (
        evidence_id, media_type, file_url, file_size_bytes, captured_at, sort_order
    ) VALUES (
        demo_evidence, 'image', 'demo://replace-with-object-storage-key', 1,
        clock_timestamp(), 1
    ) ON CONFLICT (evidence_id, sort_order) DO NOTHING;

    INSERT INTO checkpoint (
        checkpoint_id, checkpoint_name, description, location, risk_level, status,
        created_by_app_user_id, expires_at
    ) VALUES (
        demo_checkpoint, 'Demo Safe Point', 'Demo community assistance point.',
        ST_SetSRID(ST_MakePoint(106.70150, 10.77720), 4326), 'low', 'approved', demo_customer,
        clock_timestamp() + INTERVAL '24 hours'
    ) ON CONFLICT (checkpoint_id) DO NOTHING;

    INSERT INTO dangerous_route (
        route_id, route_name, description, path_geometry, risk_level, status,
        created_by_staff_id, expires_at
    ) VALUES (
        demo_route, 'Demo Risk Route', 'Demo route used for map testing.',
        ST_SetSRID(ST_GeomFromText('LINESTRING(106.7000 10.7760,106.7020 10.7780)'), 4326),
        'medium', 'approved', demo_admin, clock_timestamp() + INTERVAL '24 hours'
    ) ON CONFLICT (route_id) DO NOTHING;

    INSERT INTO danger_zone (
        zone_id, zone_name, description, created_type, created_by_staff_id,
        boundary_geometry, risk_level, status, expires_at
    ) VALUES (
        demo_zone, 'Demo Caution Zone', 'Demo polygon for map testing.', 'MANUAL', demo_admin,
        ST_SetSRID(ST_GeomFromText('POLYGON((106.7000 10.7760,106.7030 10.7760,106.7030 10.7790,106.7000 10.7790,106.7000 10.7760))'), 4326),
        'medium', 'approved', clock_timestamp() + INTERVAL '24 hours'
    ) ON CONFLICT (zone_id) DO NOTHING;

    INSERT INTO danger_zone_checkpoint (danger_zone_checkpoint_id, danger_zone_id, checkpoint_id)
    VALUES (uuidv7(), demo_zone, demo_checkpoint)
    ON CONFLICT (danger_zone_id, checkpoint_id) DO NOTHING;

    INSERT INTO comment (
        comment_id, author_user_id, checkpoint_id, content, status
    ) VALUES (
        demo_comment, demo_customer, demo_checkpoint, 'Demo comment on the safe point.', 'published'
    ) ON CONFLICT (comment_id) DO NOTHING;

    INSERT INTO report (
        report_id, reporter_user_id, route_id, reason, status
    ) VALUES (
        demo_report, demo_customer, demo_route, 'Demo report for moderation testing.', 'pending'
    ) ON CONFLICT (report_id) DO NOTHING;

    INSERT INTO notification (
        notification_id, created_by_staff_id, notification_type, title, content,
        target_type, target_id
    ) VALUES (
        demo_notification, demo_dispatcher, 'sos_update', 'Demo SOS update',
        'A demo supporter is currently en route to the SOS location.', 'sos_request', demo_sos
    ) ON CONFLICT (notification_id) DO NOTHING;

    INSERT INTO notification_recipient (
        recipient_id, notification_id, app_user_id, delivery_status, delivered_at
    ) VALUES (
        demo_recipient, demo_notification, demo_customer, 'delivered', clock_timestamp()
    ) ON CONFLICT (recipient_id) DO NOTHING;

    INSERT INTO credibility_rule (
        rule_id, rule_name, event_type, point_delta, is_active, created_by_staff_id
    ) VALUES (
        demo_rule, 'Demo completed rescue reward', 'rescue_completed', 10, true, demo_admin
    ) ON CONFLICT (rule_id) DO NOTHING;

    INSERT INTO credibility_restriction_rule (
        restriction_rule_id, restriction_name, min_score, max_score,
        action_code, description, is_active, updated_by_staff_id
    ) VALUES (
        demo_restriction, 'Demo low credibility restriction', 0, 20,
        'CREATE_SOS_SHORTCUT', 'Demo restriction for policy evaluation testing.', true, demo_admin
    ) ON CONFLICT (restriction_rule_id) DO NOTHING;

    INSERT INTO violation_behavior (
        behavior_id, behavior_code, behavior_name, description, severity, is_active
    ) VALUES (
        demo_behavior, 'DEMO_FALSE_REPORT', 'Demo false report',
        'Demo behavior used to test moderation and violation workflows.', 'medium', true
    ) ON CONFLICT (behavior_id) DO NOTHING;

    INSERT INTO penalty (
        penalty_id, behavior_id, penalty_name, credibility_deduction,
        suspension_minutes, is_active, created_by_staff_id
    ) VALUES (
        demo_penalty, demo_behavior, 'Demo warning', 5, 0, true, demo_admin
    ) ON CONFLICT (penalty_id) DO NOTHING;

    INSERT INTO violation_record (
        violation_record_id, user_id, behavior_id, penalty_id, source_report_id,
        handled_by_staff_id, status, applied_credibility_deduction,
        applied_suspension_minutes, reason
    ) VALUES (
        demo_violation, demo_customer, demo_behavior, demo_penalty, demo_report,
        demo_admin, 'pending', 5, 0, 'Demo violation record for workflow testing.'
    ) ON CONFLICT (violation_record_id) DO NOTHING;

    INSERT INTO credibility_history (
        history_id, user_id, rule_id, violation_record_id, point_delta,
        balance_after, reason, idempotency_key
    ) VALUES (
        demo_cred_history, demo_customer, demo_rule, demo_violation, -10,
        80, 'Demo credibility history entry.', 'demo-credibility-history-001'
    ) ON CONFLICT (history_id) DO NOTHING;

    INSERT INTO supporter_performance (
        supporter_user_id, completed_rescues, cancelled_rescues,
        average_response_seconds, current_support_points
    ) VALUES (
        demo_supporter, 4, 1, 185.50, 40
    ) ON CONFLICT (supporter_user_id) DO NOTHING;

    INSERT INTO support_point_history (
        support_point_history_id, supporter_user_id, rescue_request_id, point_delta,
        balance_after, event_type, reason, idempotency_key
    ) VALUES (
        demo_support_history, demo_supporter, demo_rescue, 10, 40,
        'rescue_reward', 'Demo completed-support contribution.', 'demo-support-history-001'
    ) ON CONFLICT (support_point_history_id) DO NOTHING;

    INSERT INTO point_restore_request (
        restore_request_id, requester_user_id, credibility_history_id,
        request_content, status, review_note, reviewed_by_staff_id, reviewed_at
    ) VALUES (
        demo_restore, demo_customer, demo_cred_history,
        'Demo request to restore points for workflow testing.', 'rejected',
        'Demo request closed so the restore-request flow can be tested again.',
        demo_admin, clock_timestamp()
    ) ON CONFLICT (restore_request_id) DO NOTHING;

    INSERT INTO ai_chat_log (
        ai_chat_log_id, user_id, session_key, user_message, ai_response,
        model_name, status, completed_at
    ) VALUES (
        demo_ai_chat, demo_customer, '0199a008-0000-7000-8000-000000000010',
        'Where is the nearest safe point?', 'The nearest demo safe point is available on the map.',
        'demo-model', 'completed', clock_timestamp()
    ) ON CONFLICT (ai_chat_log_id) DO NOTHING;

    INSERT INTO ai_analysis_result (
        analysis_id, target_app_user_id, route_id, analysis_type, result_payload,
        confidence_score, model_version, review_status
    ) VALUES (
        demo_analysis, demo_customer, demo_route, 'danger_assessment',
        '{"label":"medium_risk","reason":"Demo analysis result"}'::jsonb,
        0.8500, 'demo-model-v1', 'unreviewed'
    ) ON CONFLICT (analysis_id) DO NOTHING;

    INSERT INTO system_activity_log (
        activity_log_id, actor_staff_id, action_code, entity_type, entity_id,
        result, request_id, metadata
    ) VALUES (
        demo_activity, demo_admin, 'DEMO_SEED', 'sos_request', demo_sos,
        'success', '0199a008-0000-7000-8000-000000000011',
        '{"source":"sample_data.sql","environment":"demo"}'::jsonb
    ) ON CONFLICT (activity_log_id) DO NOTHING;
END $$;

-- Canonical violation behavior and penalty catalog consolidated from the
-- legacy data migrations. The demo Administrator created above is used as
-- the audit owner for seeded penalties.
+-- --------------------------------------------------------------------------
-- Consolidated from legacy script: insert_violation_behaviors.sql
-- --------------------------------------------------------------------------
-- ============================================================================
-- Community Emergency Support and Safety Alert System
-- Script: insert_violation_behaviors.sql
-- Description: Seed violation behaviors and default penalties (English)
-- Database: PostgreSQL (Neon DB)
-- ============================================================================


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

-- --------------------------------------------------------------------------
-- Consolidated from legacy script: 20261105_add_missing_violation_behaviors_and_penalties.sql
-- --------------------------------------------------------------------------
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

-- --------------------------------------------------------------------------
-- Consolidated from legacy script: 20261105_rebalance_credibility_penalties.sql
-- --------------------------------------------------------------------------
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

-- --------------------------------------------------------------------------
-- Consolidated from legacy script: 20261112_rebalance_supporter_point_penalties.sql
-- --------------------------------------------------------------------------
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

-- --------------------------------------------------------------------------
-- Consolidated from legacy script: 20261117_add_feature_restriction_violation_behaviors.sql
-- --------------------------------------------------------------------------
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

COMMIT;

-- Demo identities (OAuth-only, no password is stored):
-- demo.customer@example.test
-- demo.supporter@example.test
-- demo.admin@example.test
-- demo.dispatcher@example.test

-- Verification:
-- SELECT count(*) FROM app_user WHERE connection_code LIKE 'DEMO-%';
-- SELECT sos_request_id, status, ST_AsText(location) FROM sos_request WHERE sos_request_id = '0199a003-0000-7000-8000-000000000003';
