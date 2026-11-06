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

COMMIT;

-- Demo identities (OAuth-only, no password is stored):
-- demo.customer@example.test
-- demo.supporter@example.test
-- demo.admin@example.test
-- demo.dispatcher@example.test

-- Verification:
-- SELECT count(*) FROM app_user WHERE connection_code LIKE 'DEMO-%';
-- SELECT sos_request_id, status, ST_AsText(location) FROM sos_request WHERE sos_request_id = '0199a003-0000-7000-8000-000000000003';
