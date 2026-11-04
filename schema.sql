--
-- PostgreSQL database dump
--

\restrict FyiQeVzlo6MsofEteGXRRnV7f5sZggffykma1ZSHX83nTLoPi2Ryvtc6kXaw4By

-- Dumped from database version 18.6 (ac70818)
-- Dumped by pg_dump version 18.6

SET statement_timeout = 0;
SET lock_timeout = 0;
SET idle_in_transaction_session_timeout = 0;
SET transaction_timeout = 0;
SET client_encoding = 'UTF8';
SET standard_conforming_strings = on;
SELECT pg_catalog.set_config('search_path', '', false);
SET check_function_bodies = false;
SET xmloption = content;
SET client_min_messages = warning;
SET row_security = off;

--
-- Name: postgis; Type: EXTENSION; Schema: -; Owner: -
--

CREATE EXTENSION IF NOT EXISTS postgis WITH SCHEMA public;


--
-- Name: EXTENSION postgis; Type: COMMENT; Schema: -; Owner: -
--

COMMENT ON EXTENSION postgis IS 'PostGIS geometry and geography spatial types and functions';


--
-- Name: set_updated_at(); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION public.set_updated_at() RETURNS trigger
    LANGUAGE plpgsql
    AS $$
BEGIN
    NEW.updated_at = clock_timestamp();
    RETURN NEW;
END;
$$;


SET default_tablespace = '';

SET default_table_access_method = heap;

--
-- Name: ai_analysis_result; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.ai_analysis_result (
    analysis_id uuid DEFAULT uuidv7() NOT NULL,
    target_app_user_id uuid,
    target_staff_id uuid,
    checkpoint_id uuid,
    route_id uuid,
    zone_id uuid,
    comment_id uuid,
    analysis_type character varying(30) NOT NULL,
    result_payload jsonb NOT NULL,
    confidence_score numeric(5,4),
    model_version character varying(100) NOT NULL,
    review_status character varying(30) DEFAULT 'unreviewed'::character varying NOT NULL,
    reviewed_by_staff_id uuid,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    CONSTRAINT ai_analysis_result_analysis_type_check CHECK (((analysis_type)::text = ANY ((ARRAY['spam_detection'::character varying, 'danger_assessment'::character varying, 'content_moderation'::character varying])::text[]))),
    CONSTRAINT ai_analysis_result_confidence_score_check CHECK (((confidence_score IS NULL) OR ((confidence_score >= (0)::numeric) AND (confidence_score <= (1)::numeric)))),
    CONSTRAINT ai_analysis_result_review_status_check CHECK (((review_status)::text = ANY ((ARRAY['unreviewed'::character varying, 'accepted'::character varying, 'rejected'::character varying])::text[])))
);


--
-- Name: ai_chat_log; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.ai_chat_log (
    ai_chat_log_id uuid DEFAULT uuidv7() NOT NULL,
    user_id uuid NOT NULL,
    session_key uuid NOT NULL,
    user_message text NOT NULL,
    ai_response text,
    model_name character varying(150) NOT NULL,
    status character varying(30) DEFAULT 'pending'::character varying NOT NULL,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    completed_at timestamp with time zone,
    CONSTRAINT ai_chat_log_status_check CHECK (((status)::text = ANY ((ARRAY['pending'::character varying, 'completed'::character varying, 'failed'::character varying])::text[])))
);


--
-- Name: app_user; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.app_user (
    app_user_id uuid DEFAULT uuidv7() NOT NULL,
    connection_code character varying(100) NOT NULL,
    user_type character varying(30) NOT NULL,
    credibility_score integer DEFAULT 0 NOT NULL,
    date_of_birth date,
    gender character varying(20),
    address text,
    supporter_status character varying(30),
    email character varying(254) NOT NULL,
    phone_number character varying(20),
    full_name character varying(150) NOT NULL,
    avatar_url character varying(2048),
    status character varying(30) DEFAULT 'pending'::character varying NOT NULL,
    email_verified_at timestamp with time zone,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    password_hash character varying(60),
    google_sub character varying(255),
    content_template text DEFAULT ''::text NOT NULL,
    countdown_seconds integer DEFAULT 5 NOT NULL,
    auto_record_evidence boolean DEFAULT false NOT NULL,
    notify_contacts boolean DEFAULT false NOT NULL,
    sos_settings_updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    use_contact_settings boolean DEFAULT true NOT NULL,
    notify_safety_circle boolean DEFAULT false NOT NULL,
    share_live_location boolean DEFAULT true NOT NULL,
    is_available_for_support boolean DEFAULT false NOT NULL,
    province_code character varying(2),
    commune_code character varying(5),
    suspended_until timestamp with time zone,
    suspension_is_permanent boolean DEFAULT false NOT NULL,
    support_location public.geometry(Point,4326),
    support_location_captured_at timestamp with time zone,
    CONSTRAINT app_user_countdown_seconds_check CHECK ((countdown_seconds >= 0)),
    CONSTRAINT app_user_status_check CHECK (((status)::text = ANY ((ARRAY['pending'::character varying, 'active'::character varying, 'suspended'::character varying, 'deleted'::character varying])::text[]))),
    CONSTRAINT app_user_supporter_status_check CHECK (((supporter_status)::text = ANY ((ARRAY['pending'::character varying, 'active'::character varying, 'suspended'::character varying, 'inactive'::character varying])::text[]))),
    CONSTRAINT app_user_user_type_check CHECK (((user_type)::text = ANY ((ARRAY['Customer'::character varying, 'Supporter'::character varying])::text[]))),
    CONSTRAINT ck_app_user_address_codes CHECK ((((province_code IS NULL) AND (commune_code IS NULL)) OR (((province_code)::text ~ '^[0-9]{2}$'::text) AND ((commune_code)::text ~ '^[0-9]{5}$'::text)))),
    CONSTRAINT ck_app_user_auth CHECK (((password_hash IS NOT NULL) OR (google_sub IS NOT NULL))),
    CONSTRAINT ck_app_user_credibility_score CHECK (((credibility_score >= 0) AND (credibility_score <= 100))),
    CONSTRAINT ck_app_user_support_availability CHECK ((((user_type)::text = 'Supporter'::text) OR (is_available_for_support = false))),
    CONSTRAINT ck_app_user_supporter_status CHECK ((((user_type)::text = 'Supporter'::text) OR (supporter_status IS NULL)))
);


--
-- Name: COLUMN app_user.notify_contacts; Type: COMMENT; Schema: public; Owner: -
--

COMMENT ON COLUMN public.app_user.notify_contacts IS 'Whether the main SOS flow publishes notifications to Supporters.';


--
-- Name: COLUMN app_user.use_contact_settings; Type: COMMENT; Schema: public; Owner: -
--

COMMENT ON COLUMN public.app_user.use_contact_settings IS 'Whether the main SOS flow uses SMS and call channels configured in Contact Setting.';


--
-- Name: COLUMN app_user.notify_safety_circle; Type: COMMENT; Schema: public; Owner: -
--

COMMENT ON COLUMN public.app_user.notify_safety_circle IS 'Whether the main SOS flow notifies accepted Safety Circle participants.';


--
-- Name: auth_token; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.auth_token (
    token_id uuid DEFAULT uuidv7() NOT NULL,
    app_user_id uuid,
    staff_id uuid,
    purpose character varying(30) NOT NULL,
    token_hash character varying(64) NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    used_at timestamp with time zone,
    attempt_count integer DEFAULT 0 NOT NULL,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    CONSTRAINT auth_token_attempt_count_check CHECK ((attempt_count >= 0)),
    CONSTRAINT auth_token_purpose_check CHECK (((purpose)::text = ANY (ARRAY['email_verification'::text, 'password_reset'::text, 'evidence_recovery'::text, 'otp'::text, 'ACCESS_TOKEN'::text, 'REFRESH_TOKEN'::text, 'ACCESS_TOKEN'::text, 'REFRESH_TOKEN'::text, 'ACCESS'::text, 'REFRESH'::text]))),
    CONSTRAINT ck_auth_token_owner CHECK (((app_user_id IS NOT NULL) <> (staff_id IS NOT NULL)))
);


--
-- Name: checkpoint; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.checkpoint (
    checkpoint_id uuid DEFAULT uuidv7() NOT NULL,
    checkpoint_name character varying(150) NOT NULL,
    description text,
    location public.geometry(Point,4326) NOT NULL,
    risk_level character varying(30) NOT NULL,
    status character varying(30) DEFAULT 'pending'::character varying NOT NULL,
    created_by_app_user_id uuid,
    created_by_staff_id uuid,
    reviewed_by_staff_id uuid,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    client_request_id uuid,
    image_file_name character varying(100),
    image_owner_id uuid,
    visibility character varying(20) DEFAULT 'public'::character varying NOT NULL,
    expires_at timestamp with time zone,
    CONSTRAINT checkpoint_risk_level_check CHECK (((risk_level)::text = ANY ((ARRAY['unknown'::character varying, 'low'::character varying, 'medium'::character varying, 'high'::character varying, 'critical'::character varying])::text[]))),
    CONSTRAINT checkpoint_status_check CHECK (((status)::text = ANY ((ARRAY['pending'::character varying, 'approved'::character varying, 'rejected'::character varying, 'archived'::character varying])::text[]))),
    CONSTRAINT ck_checkpoint_creator CHECK (((created_by_app_user_id IS NOT NULL) OR (created_by_staff_id IS NOT NULL))),
    CONSTRAINT ck_checkpoint_visibility CHECK (((visibility)::text = ANY ((ARRAY['public'::character varying, 'private'::character varying])::text[])))
);


--
-- Name: comment; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.comment (
    comment_id uuid DEFAULT uuidv7() NOT NULL,
    author_user_id uuid NOT NULL,
    checkpoint_id uuid,
    route_id uuid,
    zone_id uuid,
    parent_comment_id uuid,
    content text NOT NULL,
    status character varying(30) DEFAULT 'pending'::character varying NOT NULL,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    CONSTRAINT ck_comment_target CHECK ((num_nonnulls(checkpoint_id, route_id, zone_id) = 1)),
    CONSTRAINT comment_status_check CHECK (((status)::text = ANY ((ARRAY['pending'::character varying, 'published'::character varying, 'hidden'::character varying, 'deleted'::character varying])::text[])))
);


--
-- Name: contact; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.contact (
    contact_id uuid DEFAULT uuidv7() NOT NULL,
    owner_user_id uuid NOT NULL,
    linked_user_id uuid,
    contact_name character varying(150) NOT NULL,
    phone_number character varying(20),
    email character varying(254),
    notify_on_sos boolean DEFAULT true NOT NULL,
    share_location boolean DEFAULT true NOT NULL,
    priority_order integer DEFAULT 0 NOT NULL,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    sms_enabled boolean DEFAULT false NOT NULL,
    call_enabled boolean DEFAULT false NOT NULL,
    CONSTRAINT contact_priority_order_check CHECK ((priority_order >= 0))
);


--
-- Name: credibility_check_in; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.credibility_check_in (
    check_in_id uuid DEFAULT uuidv7() NOT NULL,
    user_id uuid NOT NULL,
    check_in_date date NOT NULL,
    streak_days integer NOT NULL,
    reward_points integer DEFAULT 0 NOT NULL,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    CONSTRAINT credibility_check_in_reward_points_check CHECK (((reward_points >= 0) AND (reward_points <= 1))),
    CONSTRAINT credibility_check_in_streak_days_check CHECK ((streak_days > 0))
);


--
-- Name: credibility_history; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.credibility_history (
    history_id uuid DEFAULT uuidv7() NOT NULL,
    user_id uuid NOT NULL,
    rule_id uuid,
    violation_record_id uuid,
    point_delta integer NOT NULL,
    balance_after integer NOT NULL,
    reason text NOT NULL,
    idempotency_key text NOT NULL,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL
);


--
-- Name: credibility_restriction_rule; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.credibility_restriction_rule (
    restriction_rule_id uuid DEFAULT uuidv7() NOT NULL,
    restriction_name character varying(150) NOT NULL,
    min_score integer NOT NULL,
    max_score integer NOT NULL,
    action_code character varying(100) NOT NULL,
    description text NOT NULL,
    is_active boolean DEFAULT true NOT NULL,
    updated_by_staff_id uuid NOT NULL,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    CONSTRAINT credibility_restriction_rule_check CHECK ((min_score <= max_score))
);


--
-- Name: credibility_rule; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.credibility_rule (
    rule_id uuid DEFAULT uuidv7() NOT NULL,
    rule_name character varying(150) NOT NULL,
    event_type character varying(30) NOT NULL,
    point_delta integer NOT NULL,
    daily_point_limit integer,
    max_occurrences_per_day integer,
    threshold_value numeric(12,2),
    is_active boolean DEFAULT true NOT NULL,
    created_by_staff_id uuid NOT NULL,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    CONSTRAINT credibility_rule_daily_point_limit_check CHECK (((daily_point_limit IS NULL) OR (daily_point_limit >= 0))),
    CONSTRAINT credibility_rule_max_occurrences_per_day_check CHECK (((max_occurrences_per_day IS NULL) OR (max_occurrences_per_day >= 0)))
);


--
-- Name: danger_zone; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.danger_zone (
    zone_id uuid DEFAULT uuidv7() NOT NULL,
    zone_name character varying(150) NOT NULL,
    description text,
    created_type character varying(30) NOT NULL,
    created_by_staff_id uuid,
    boundary_geometry public.geometry(Polygon,4326) NOT NULL,
    risk_level character varying(30) NOT NULL,
    status character varying(30) DEFAULT 'pending'::character varying NOT NULL,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    expires_at timestamp with time zone,
    CONSTRAINT ck_zone_creator CHECK (((((created_type)::text = 'MANUAL'::text) AND (created_by_staff_id IS NOT NULL)) OR (((created_type)::text = 'AUTOMATIC'::text) AND (created_by_staff_id IS NULL)))),
    CONSTRAINT danger_zone_created_type_check CHECK (((created_type)::text = ANY ((ARRAY['MANUAL'::character varying, 'AUTOMATIC'::character varying])::text[]))),
    CONSTRAINT danger_zone_risk_level_check CHECK (((risk_level)::text = ANY ((ARRAY['unknown'::character varying, 'low'::character varying, 'medium'::character varying, 'high'::character varying, 'critical'::character varying])::text[]))),
    CONSTRAINT danger_zone_status_check CHECK (((status)::text = ANY ((ARRAY['pending'::character varying, 'approved'::character varying, 'rejected'::character varying, 'archived'::character varying])::text[])))
);


--
-- Name: danger_zone_checkpoint; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.danger_zone_checkpoint (
    danger_zone_checkpoint_id uuid DEFAULT uuidv7() NOT NULL,
    danger_zone_id uuid NOT NULL,
    checkpoint_id uuid NOT NULL,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL
);


--
-- Name: dangerous_route; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.dangerous_route (
    route_id uuid DEFAULT uuidv7() NOT NULL,
    route_name character varying(150) NOT NULL,
    description text,
    path_geometry public.geometry(LineString,4326) NOT NULL,
    risk_level character varying(30) NOT NULL,
    status character varying(30) DEFAULT 'pending'::character varying NOT NULL,
    created_by_app_user_id uuid,
    created_by_staff_id uuid,
    reviewed_by_staff_id uuid,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    image_file_name character varying(255),
    image_owner_id uuid,
    expires_at timestamp with time zone,
    visibility character varying(20) DEFAULT 'public'::character varying NOT NULL,
    CONSTRAINT ck_route_creator CHECK (((created_by_app_user_id IS NOT NULL) OR (created_by_staff_id IS NOT NULL))),
    CONSTRAINT ck_route_visibility CHECK (((visibility)::text = ANY ((ARRAY['public'::character varying, 'private'::character varying])::text[]))),
    CONSTRAINT dangerous_route_risk_level_check CHECK (((risk_level)::text = ANY ((ARRAY['unknown'::character varying, 'low'::character varying, 'medium'::character varying, 'high'::character varying, 'critical'::character varying])::text[]))),
    CONSTRAINT dangerous_route_status_check CHECK (((status)::text = ANY ((ARRAY['pending'::character varying, 'approved'::character varying, 'rejected'::character varying, 'archived'::character varying])::text[])))
);


--
-- Name: ekyc_verification; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.ekyc_verification (
    verification_id uuid DEFAULT uuidv7() NOT NULL,
    app_user_id uuid NOT NULL,
    provider_reference character varying(255),
    status character varying(30) NOT NULL,
    document_reference text,
    submitted_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    reviewed_at timestamp with time zone,
    reviewed_by_staff_id uuid,
    rejection_reason text,
    CONSTRAINT ekyc_verification_status_check CHECK (((status)::text = ANY ((ARRAY['pending'::character varying, 'processing'::character varying, 'approved'::character varying, 'rejected'::character varying])::text[])))
);


--
-- Name: evidence; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.evidence (
    evidence_id uuid DEFAULT uuidv7() NOT NULL,
    owner_user_id uuid NOT NULL,
    sos_request_id uuid,
    evidence_title character varying(150) NOT NULL,
    description text,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    deleted_at timestamp with time zone,
    evidence_group_id uuid NOT NULL,
    version_number integer DEFAULT 1 NOT NULL,
    version_status character varying(20) DEFAULT 'ACTIVE'::character varying NOT NULL,
    hidden_at timestamp with time zone,
    CONSTRAINT ck_evidence_version_number CHECK ((version_number > 0)),
    CONSTRAINT ck_evidence_version_status CHECK (((version_status)::text = ANY ((ARRAY['ACTIVE'::character varying, 'HIDDEN'::character varying])::text[])))
);


--
-- Name: evidence_attachment; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.evidence_attachment (
    evidence_attachment_id uuid DEFAULT uuidv7() NOT NULL,
    evidence_id uuid NOT NULL,
    media_type character varying(20) NOT NULL,
    file_url character varying(2048) NOT NULL,
    file_size_bytes bigint NOT NULL,
    captured_at timestamp with time zone,
    sort_order integer NOT NULL,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    CONSTRAINT ck_evidence_attachment_file_size CHECK (((file_size_bytes > 0) AND (file_size_bytes <= 20971520))),
    CONSTRAINT ck_evidence_attachment_media_type CHECK (((media_type)::text = ANY ((ARRAY['image'::character varying, 'video'::character varying, 'audio'::character varying])::text[]))),
    CONSTRAINT ck_evidence_attachment_sort_order CHECK (((sort_order >= 1) AND (sort_order <= 5)))
);


--
-- Name: evidence_file_deletion; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.evidence_file_deletion (
    owner_user_id uuid NOT NULL,
    file_name character varying(128) NOT NULL,
    queued_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL
);


--
-- Name: evidence_password; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.evidence_password (
    user_id uuid NOT NULL,
    password_hash character varying(60) NOT NULL,
    failed_attempt_count integer DEFAULT 0 NOT NULL,
    locked_until timestamp with time zone,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    is_enabled boolean DEFAULT false NOT NULL,
    CONSTRAINT evidence_password_failed_attempt_count_check CHECK ((failed_attempt_count >= 0))
);


--
-- Name: login_device; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.login_device (
    login_device_id uuid DEFAULT uuidv7() NOT NULL,
    app_user_id uuid,
    staff_id uuid,
    device_identifier text NOT NULL,
    device_name character varying(150),
    platform character varying(20) NOT NULL,
    refresh_token_hash character varying(64) NOT NULL,
    ip_address inet,
    last_seen_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    revoked_at timestamp with time zone,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    push_token character varying(4096),
    push_token_updated_at timestamp with time zone,
    CONSTRAINT ck_login_device_owner CHECK (((app_user_id IS NOT NULL) <> (staff_id IS NOT NULL))),
    CONSTRAINT login_device_platform_check CHECK (((platform)::text = ANY ((ARRAY['web'::character varying, 'android'::character varying, 'ios'::character varying])::text[])))
);


--
-- Name: notification; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.notification (
    notification_id uuid DEFAULT uuidv7() NOT NULL,
    created_by_app_user_id uuid,
    created_by_staff_id uuid,
    notification_type character varying(30) NOT NULL,
    title character varying(150) NOT NULL,
    content text NOT NULL,
    target_type character varying(30),
    target_id uuid,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    expires_at timestamp with time zone,
    lifecycle_status character varying(20) DEFAULT 'sent'::character varying NOT NULL,
    target_audiences text[] DEFAULT ARRAY[]::text[] NOT NULL,
    recipient_scope character varying(20) DEFAULT 'all'::character varying NOT NULL,
    province_code character varying(2),
    commune_code character varying(5),
    scheduled_at timestamp with time zone,
    processing_started_at timestamp with time zone,
    sent_at timestamp with time zone,
    failed_at timestamp with time zone,
    failure_reason character varying(1000),
    delivery_attempts integer DEFAULT 0 NOT NULL,
    is_hidden_by_creator boolean DEFAULT false NOT NULL,
    CONSTRAINT ck_notification_attempts CHECK ((delivery_attempts >= 0)),
    CONSTRAINT ck_notification_lifecycle_status CHECK (((lifecycle_status)::text = ANY ((ARRAY['scheduled'::character varying, 'processing'::character varying, 'sent'::character varying, 'failed'::character varying])::text[]))),
    CONSTRAINT ck_notification_location_scope CHECK (((((recipient_scope)::text = 'all'::text) AND (province_code IS NULL) AND (commune_code IS NULL)) OR (((recipient_scope)::text = 'by_location'::text) AND ((province_code)::text ~ '^[0-9]{2}$'::text) AND ((commune_code IS NULL) OR ((commune_code)::text ~ '^[0-9]{5}$'::text))))),
    CONSTRAINT ck_notification_recipient_scope CHECK (((recipient_scope)::text = ANY ((ARRAY['all'::character varying, 'by_location'::character varying])::text[]))),
    CONSTRAINT ck_notification_schedule CHECK ((((lifecycle_status)::text <> 'scheduled'::text) OR (scheduled_at IS NOT NULL)))
);


--
-- Name: notification_recipient; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.notification_recipient (
    recipient_id uuid DEFAULT uuidv7() NOT NULL,
    notification_id uuid NOT NULL,
    app_user_id uuid,
    staff_id uuid,
    delivery_status character varying(30) DEFAULT 'pending'::character varying NOT NULL,
    delivered_at timestamp with time zone,
    read_at timestamp with time zone,
    is_hidden boolean DEFAULT false NOT NULL,
    last_error character varying(1000),
    CONSTRAINT ck_notification_recipient_owner CHECK (((app_user_id IS NOT NULL) <> (staff_id IS NOT NULL))),
    CONSTRAINT notification_recipient_delivery_status_check CHECK (((delivery_status)::text = ANY ((ARRAY['pending'::character varying, 'delivered'::character varying, 'dispatched'::character varying, 'failed'::character varying])::text[])))
);


--
-- Name: penalty; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.penalty (
    penalty_id uuid DEFAULT uuidv7() NOT NULL,
    behavior_id uuid NOT NULL,
    penalty_name character varying(150) NOT NULL,
    credibility_deduction integer NOT NULL,
    suspension_minutes integer NOT NULL,
    is_active boolean DEFAULT true NOT NULL,
    created_by_staff_id uuid NOT NULL,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    is_permanent_suspension boolean DEFAULT false NOT NULL,
    CONSTRAINT ck_penalty_credibility_deduction CHECK (((credibility_deduction >= 0) AND (credibility_deduction <= 100))),
    CONSTRAINT ck_penalty_permanent_suspension CHECK (((NOT is_permanent_suspension) OR (suspension_minutes = 0))),
    CONSTRAINT penalty_credibility_deduction_check CHECK ((credibility_deduction >= 0)),
    CONSTRAINT penalty_suspension_minutes_check CHECK ((suspension_minutes >= 0))
);


--
-- Name: point_restore_request; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.point_restore_request (
    restore_request_id uuid DEFAULT uuidv7() NOT NULL,
    requester_user_id uuid NOT NULL,
    credibility_history_id uuid,
    support_point_history_id uuid,
    request_content text NOT NULL,
    status character varying(30) DEFAULT 'pending'::character varying NOT NULL,
    restored_points integer,
    review_note text,
    reviewed_by_staff_id uuid,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    reviewed_at timestamp with time zone,
    CONSTRAINT ck_restore_decision CHECK (((((status)::text = 'pending'::text) AND (reviewed_by_staff_id IS NULL) AND (reviewed_at IS NULL)) OR ((status)::text <> 'pending'::text))),
    CONSTRAINT ck_restore_source CHECK ((num_nonnulls(credibility_history_id, support_point_history_id) = 1)),
    CONSTRAINT point_restore_request_restored_points_check CHECK (((restored_points IS NULL) OR (restored_points >= 0))),
    CONSTRAINT point_restore_request_status_check CHECK (((status)::text = ANY ((ARRAY['pending'::character varying, 'approved'::character varying, 'rejected'::character varying])::text[])))
);


--
-- Name: report; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.report (
    report_id uuid DEFAULT uuidv7() NOT NULL,
    reporter_user_id uuid NOT NULL,
    checkpoint_id uuid,
    route_id uuid,
    zone_id uuid,
    comment_id uuid,
    reported_app_user_id uuid,
    reported_staff_id uuid,
    reason text NOT NULL,
    status character varying(30) DEFAULT 'pending'::character varying NOT NULL,
    reviewed_by_staff_id uuid,
    review_note text,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    reviewed_at timestamp with time zone,
    sos_request_id uuid,
    image_url text,
    CONSTRAINT ck_report_target CHECK ((num_nonnulls(checkpoint_id, route_id, zone_id, comment_id, reported_app_user_id, reported_staff_id, sos_request_id) = 1)),
    CONSTRAINT report_status_check CHECK (((status)::text = ANY ((ARRAY['pending'::character varying, 'reviewing'::character varying, 'valid'::character varying, 'invalid'::character varying])::text[])))
);


--
-- Name: COLUMN report.sos_request_id; Type: COMMENT; Schema: public; Owner: -
--

COMMENT ON COLUMN public.report.sos_request_id IS 'SOS target of this report; exactly one report target must be populated.';


--
-- Name: COLUMN report.image_url; Type: COMMENT; Schema: public; Owner: -
--

COMMENT ON COLUMN public.report.image_url IS 'Optional Cloudinary report image; null when no image is attached.';


--
-- Name: rescue_request; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.rescue_request (
    rescue_request_id uuid DEFAULT uuidv7() NOT NULL,
    sos_request_id uuid NOT NULL,
    supporter_user_id uuid NOT NULL,
    dispatcher_staff_id uuid,
    status character varying(30) DEFAULT 'pending'::character varying NOT NULL,
    assigned_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    responded_at timestamp with time zone,
    completed_at timestamp with time zone,
    cancel_reason text,
    CONSTRAINT rescue_request_status_check CHECK (((status)::text = ANY ((ARRAY['pending'::character varying, 'accepted'::character varying, 'en_route'::character varying, 'arrived'::character varying, 'completed'::character varying, 'declined'::character varying, 'cancelled'::character varying])::text[])))
);


--
-- Name: safety_circle; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.safety_circle (
    circle_id uuid DEFAULT uuidv7() NOT NULL,
    owner_user_id uuid NOT NULL,
    circle_name character varying(150) NOT NULL,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL
);


--
-- Name: safety_circle_member; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.safety_circle_member (
    circle_member_id uuid DEFAULT uuidv7() NOT NULL,
    circle_id uuid NOT NULL,
    member_user_id uuid NOT NULL,
    evocative_name character varying(150),
    status character varying(30) NOT NULL,
    location_sharing_consent boolean DEFAULT false NOT NULL,
    invited_at timestamp with time zone,
    joined_at timestamp with time zone,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    CONSTRAINT safety_circle_member_status_check CHECK (((status)::text = ANY ((ARRAY['invited'::character varying, 'accepted'::character varying, 'declined'::character varying, 'removed'::character varying])::text[])))
);


--
-- Name: sos_extension_device; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.sos_extension_device (
    extension_device_id uuid DEFAULT uuidv7() NOT NULL,
    owner_user_id uuid NOT NULL,
    device_serial character varying(100) NOT NULL,
    device_name character varying(150) NOT NULL,
    status character varying(30) NOT NULL,
    paired_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    last_connected_at timestamp with time zone,
    revoked_at timestamp with time zone,
    CONSTRAINT sos_extension_device_status_check CHECK (((status)::text = ANY ((ARRAY['paired'::character varying, 'disconnected'::character varying, 'revoked'::character varying])::text[])))
);


--
-- Name: sos_request; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.sos_request (
    sos_request_id uuid DEFAULT uuidv7() NOT NULL,
    requester_user_id uuid NOT NULL,
    shortcut_id uuid,
    extension_device_id uuid,
    message_snapshot text NOT NULL,
    settings_snapshot jsonb NOT NULL,
    location public.geometry(Point,4326) NOT NULL,
    location_captured_at timestamp with time zone NOT NULL,
    location_accuracy_m numeric(10,2),
    danger_level character varying(30) NOT NULL,
    status character varying(30) DEFAULT 'pending'::character varying NOT NULL,
    triggered_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    closed_at timestamp with time zone,
    last_location public.geometry(Point,4326),
    last_location_captured_at timestamp with time zone,
    CONSTRAINT sos_request_danger_level_check CHECK (((danger_level)::text = ANY ((ARRAY['low'::character varying, 'medium'::character varying, 'high'::character varying, 'critical'::character varying])::text[]))),
    CONSTRAINT sos_request_location_accuracy_m_check CHECK (((location_accuracy_m IS NULL) OR (location_accuracy_m >= (0)::numeric))),
    CONSTRAINT sos_request_status_check CHECK (((status)::text = ANY ((ARRAY['pending'::character varying, 'active'::character varying, 'resolved'::character varying, 'cancelled'::character varying, 'false_alarm'::character varying])::text[])))
);


--
-- Name: sos_shortcut; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.sos_shortcut (
    shortcut_id uuid DEFAULT uuidv7() NOT NULL,
    user_id uuid NOT NULL,
    shortcut_name character varying(150) NOT NULL,
    content_template text,
    countdown_seconds integer,
    auto_record_evidence boolean,
    notify_contacts boolean,
    is_enabled boolean DEFAULT true NOT NULL,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    use_contact_settings boolean,
    notify_safety_circle boolean,
    share_live_location boolean,
    CONSTRAINT sos_shortcut_countdown_seconds_check CHECK ((countdown_seconds >= 0))
);


--
-- Name: COLUMN sos_shortcut.notify_contacts; Type: COMMENT; Schema: public; Owner: -
--

COMMENT ON COLUMN public.sos_shortcut.notify_contacts IS 'Whether this shortcut publishes an SOS notification to Supporters; NULL inherits the main SOS setting.';


--
-- Name: COLUMN sos_shortcut.use_contact_settings; Type: COMMENT; Schema: public; Owner: -
--

COMMENT ON COLUMN public.sos_shortcut.use_contact_settings IS 'Whether this shortcut uses SMS and call channels configured in Contact Setting; NULL inherits the main SOS setting.';


--
-- Name: COLUMN sos_shortcut.notify_safety_circle; Type: COMMENT; Schema: public; Owner: -
--

COMMENT ON COLUMN public.sos_shortcut.notify_safety_circle IS 'Whether this shortcut notifies accepted Safety Circle participants; NULL inherits the main SOS setting.';


--
-- Name: staff; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.staff (
    staff_id uuid DEFAULT uuidv7() NOT NULL,
    staff_code character varying(100) NOT NULL,
    "position" character varying(25) NOT NULL,
    assigned_area text,
    created_by_staff_id uuid,
    must_change_password boolean DEFAULT true NOT NULL,
    email character varying(254) NOT NULL,
    phone_number character varying(20),
    full_name character varying(150) NOT NULL,
    avatar_url character varying(2048),
    status character varying(30) DEFAULT 'pending'::character varying NOT NULL,
    email_verified_at timestamp with time zone,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    password_hash character varying(60),
    google_sub character varying(255),
    CONSTRAINT ck_staff_auth CHECK (((password_hash IS NOT NULL) OR (google_sub IS NOT NULL))),
    CONSTRAINT staff_position_check CHECK ((("position")::text = ANY ((ARRAY['Dispatcher'::character varying, 'MapModerator'::character varying, 'Administrator'::character varying])::text[]))),
    CONSTRAINT staff_status_check CHECK (((status)::text = ANY ((ARRAY['pending'::character varying, 'active'::character varying, 'suspended'::character varying, 'deleted'::character varying])::text[])))
);


--
-- Name: support_point_history; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.support_point_history (
    support_point_history_id uuid DEFAULT uuidv7() NOT NULL,
    supporter_user_id uuid NOT NULL,
    rescue_request_id uuid,
    point_delta integer NOT NULL,
    balance_after integer NOT NULL,
    event_type character varying(30) NOT NULL,
    reason text NOT NULL,
    approved_by_staff_id uuid,
    idempotency_key text NOT NULL,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    CONSTRAINT support_point_history_event_type_check CHECK (((event_type)::text = ANY ((ARRAY['rescue_reward'::character varying, 'penalty'::character varying, 'restoration'::character varying, 'adjustment'::character varying])::text[])))
);


--
-- Name: supporter_performance; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.supporter_performance (
    supporter_user_id uuid NOT NULL,
    completed_rescues integer DEFAULT 0 NOT NULL,
    cancelled_rescues integer DEFAULT 0 NOT NULL,
    average_response_seconds numeric(12,2),
    current_support_points integer DEFAULT 0 NOT NULL,
    updated_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    CONSTRAINT supporter_performance_average_response_seconds_check CHECK (((average_response_seconds IS NULL) OR (average_response_seconds >= (0)::numeric))),
    CONSTRAINT supporter_performance_cancelled_rescues_check CHECK ((cancelled_rescues >= 0)),
    CONSTRAINT supporter_performance_completed_rescues_check CHECK ((completed_rescues >= 0))
);


--
-- Name: system_activity_log; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.system_activity_log (
    activity_log_id uuid DEFAULT uuidv7() NOT NULL,
    actor_app_user_id uuid,
    actor_staff_id uuid,
    action_code character varying(100) NOT NULL,
    entity_type character varying(30),
    entity_id uuid,
    result character varying(20) NOT NULL,
    request_id uuid,
    ip_address inet,
    metadata jsonb,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    CONSTRAINT ck_activity_actor CHECK ((num_nonnulls(actor_app_user_id, actor_staff_id) <= 1)),
    CONSTRAINT system_activity_log_result_check CHECK (((result)::text = ANY ((ARRAY['success'::character varying, 'failure'::character varying, 'denied'::character varying])::text[])))
);


--
-- Name: violation_behavior; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.violation_behavior (
    behavior_id uuid DEFAULT uuidv7() NOT NULL,
    behavior_code character varying(100) NOT NULL,
    behavior_name character varying(150) NOT NULL,
    description text NOT NULL,
    severity character varying(20) NOT NULL,
    is_active boolean DEFAULT true NOT NULL,
    CONSTRAINT violation_behavior_severity_check CHECK (((severity)::text = ANY ((ARRAY['low'::character varying, 'medium'::character varying, 'high'::character varying, 'critical'::character varying])::text[])))
);


--
-- Name: violation_record; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.violation_record (
    violation_record_id uuid DEFAULT uuidv7() NOT NULL,
    user_id uuid NOT NULL,
    behavior_id uuid NOT NULL,
    penalty_id uuid NOT NULL,
    source_report_id uuid,
    handled_by_staff_id uuid,
    status character varying(30) DEFAULT 'pending'::character varying NOT NULL,
    applied_credibility_deduction integer NOT NULL,
    applied_suspension_minutes integer NOT NULL,
    reason text NOT NULL,
    created_at timestamp with time zone DEFAULT clock_timestamp() NOT NULL,
    resolved_at timestamp with time zone,
    applied_permanent_suspension boolean DEFAULT false NOT NULL,
    CONSTRAINT violation_record_applied_credibility_deduction_check CHECK ((applied_credibility_deduction >= 0)),
    CONSTRAINT violation_record_applied_suspension_minutes_check CHECK ((applied_suspension_minutes >= 0)),
    CONSTRAINT violation_record_status_check CHECK (((status)::text = ANY ((ARRAY['pending'::character varying, 'valid'::character varying, 'revoked'::character varying])::text[])))
);


--
-- Name: COLUMN violation_record.handled_by_staff_id; Type: COMMENT; Schema: public; Owner: -
--

COMMENT ON COLUMN public.violation_record.handled_by_staff_id IS 'Staff handling a manual decision; NULL for an automatic system decision.';


--
-- Name: ai_analysis_result ai_analysis_result_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ai_analysis_result
    ADD CONSTRAINT ai_analysis_result_pkey PRIMARY KEY (analysis_id);


--
-- Name: ai_chat_log ai_chat_log_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ai_chat_log
    ADD CONSTRAINT ai_chat_log_pkey PRIMARY KEY (ai_chat_log_id);


--
-- Name: app_user app_user_connection_code_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.app_user
    ADD CONSTRAINT app_user_connection_code_key UNIQUE (connection_code);


--
-- Name: app_user app_user_email_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.app_user
    ADD CONSTRAINT app_user_email_key UNIQUE (email);


--
-- Name: app_user app_user_google_sub_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.app_user
    ADD CONSTRAINT app_user_google_sub_key UNIQUE (google_sub);


--
-- Name: app_user app_user_phone_number_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.app_user
    ADD CONSTRAINT app_user_phone_number_key UNIQUE (phone_number);


--
-- Name: app_user app_user_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.app_user
    ADD CONSTRAINT app_user_pkey PRIMARY KEY (app_user_id);


--
-- Name: auth_token auth_token_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.auth_token
    ADD CONSTRAINT auth_token_pkey PRIMARY KEY (token_id);


--
-- Name: auth_token auth_token_token_hash_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.auth_token
    ADD CONSTRAINT auth_token_token_hash_key UNIQUE (token_hash);


--
-- Name: checkpoint checkpoint_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.checkpoint
    ADD CONSTRAINT checkpoint_pkey PRIMARY KEY (checkpoint_id);


--
-- Name: comment comment_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.comment
    ADD CONSTRAINT comment_pkey PRIMARY KEY (comment_id);


--
-- Name: contact contact_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.contact
    ADD CONSTRAINT contact_pkey PRIMARY KEY (contact_id);


--
-- Name: credibility_check_in credibility_check_in_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.credibility_check_in
    ADD CONSTRAINT credibility_check_in_pkey PRIMARY KEY (check_in_id);


--
-- Name: credibility_history credibility_history_idempotency_key_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.credibility_history
    ADD CONSTRAINT credibility_history_idempotency_key_key UNIQUE (idempotency_key);


--
-- Name: credibility_history credibility_history_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.credibility_history
    ADD CONSTRAINT credibility_history_pkey PRIMARY KEY (history_id);


--
-- Name: credibility_restriction_rule credibility_restriction_rule_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.credibility_restriction_rule
    ADD CONSTRAINT credibility_restriction_rule_pkey PRIMARY KEY (restriction_rule_id);


--
-- Name: credibility_rule credibility_rule_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.credibility_rule
    ADD CONSTRAINT credibility_rule_pkey PRIMARY KEY (rule_id);


--
-- Name: danger_zone_checkpoint danger_zone_checkpoint_danger_zone_id_checkpoint_id_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.danger_zone_checkpoint
    ADD CONSTRAINT danger_zone_checkpoint_danger_zone_id_checkpoint_id_key UNIQUE (danger_zone_id, checkpoint_id);


--
-- Name: danger_zone_checkpoint danger_zone_checkpoint_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.danger_zone_checkpoint
    ADD CONSTRAINT danger_zone_checkpoint_pkey PRIMARY KEY (danger_zone_checkpoint_id);


--
-- Name: danger_zone danger_zone_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.danger_zone
    ADD CONSTRAINT danger_zone_pkey PRIMARY KEY (zone_id);


--
-- Name: dangerous_route dangerous_route_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.dangerous_route
    ADD CONSTRAINT dangerous_route_pkey PRIMARY KEY (route_id);


--
-- Name: ekyc_verification ekyc_verification_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ekyc_verification
    ADD CONSTRAINT ekyc_verification_pkey PRIMARY KEY (verification_id);


--
-- Name: evidence_attachment evidence_attachment_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.evidence_attachment
    ADD CONSTRAINT evidence_attachment_pkey PRIMARY KEY (evidence_attachment_id);


--
-- Name: evidence_file_deletion evidence_file_deletion_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.evidence_file_deletion
    ADD CONSTRAINT evidence_file_deletion_pkey PRIMARY KEY (owner_user_id, file_name);


--
-- Name: evidence_password evidence_password_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.evidence_password
    ADD CONSTRAINT evidence_password_pkey PRIMARY KEY (user_id);


--
-- Name: evidence evidence_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.evidence
    ADD CONSTRAINT evidence_pkey PRIMARY KEY (evidence_id);


--
-- Name: login_device login_device_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.login_device
    ADD CONSTRAINT login_device_pkey PRIMARY KEY (login_device_id);


--
-- Name: login_device login_device_refresh_token_hash_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.login_device
    ADD CONSTRAINT login_device_refresh_token_hash_key UNIQUE (refresh_token_hash);


--
-- Name: notification notification_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.notification
    ADD CONSTRAINT notification_pkey PRIMARY KEY (notification_id);


--
-- Name: notification_recipient notification_recipient_notification_id_app_user_id_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.notification_recipient
    ADD CONSTRAINT notification_recipient_notification_id_app_user_id_key UNIQUE (notification_id, app_user_id);


--
-- Name: notification_recipient notification_recipient_notification_id_staff_id_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.notification_recipient
    ADD CONSTRAINT notification_recipient_notification_id_staff_id_key UNIQUE (notification_id, staff_id);


--
-- Name: notification_recipient notification_recipient_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.notification_recipient
    ADD CONSTRAINT notification_recipient_pkey PRIMARY KEY (recipient_id);


--
-- Name: penalty penalty_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.penalty
    ADD CONSTRAINT penalty_pkey PRIMARY KEY (penalty_id);


--
-- Name: point_restore_request point_restore_request_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.point_restore_request
    ADD CONSTRAINT point_restore_request_pkey PRIMARY KEY (restore_request_id);


--
-- Name: report report_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.report
    ADD CONSTRAINT report_pkey PRIMARY KEY (report_id);


--
-- Name: rescue_request rescue_request_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.rescue_request
    ADD CONSTRAINT rescue_request_pkey PRIMARY KEY (rescue_request_id);


--
-- Name: safety_circle_member safety_circle_member_circle_id_member_user_id_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.safety_circle_member
    ADD CONSTRAINT safety_circle_member_circle_id_member_user_id_key UNIQUE (circle_id, member_user_id);


--
-- Name: safety_circle_member safety_circle_member_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.safety_circle_member
    ADD CONSTRAINT safety_circle_member_pkey PRIMARY KEY (circle_member_id);


--
-- Name: safety_circle safety_circle_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.safety_circle
    ADD CONSTRAINT safety_circle_pkey PRIMARY KEY (circle_id);


--
-- Name: sos_extension_device sos_extension_device_device_serial_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.sos_extension_device
    ADD CONSTRAINT sos_extension_device_device_serial_key UNIQUE (device_serial);


--
-- Name: sos_extension_device sos_extension_device_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.sos_extension_device
    ADD CONSTRAINT sos_extension_device_pkey PRIMARY KEY (extension_device_id);


--
-- Name: sos_request sos_request_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.sos_request
    ADD CONSTRAINT sos_request_pkey PRIMARY KEY (sos_request_id);


--
-- Name: sos_shortcut sos_shortcut_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.sos_shortcut
    ADD CONSTRAINT sos_shortcut_pkey PRIMARY KEY (shortcut_id);


--
-- Name: staff staff_email_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.staff
    ADD CONSTRAINT staff_email_key UNIQUE (email);


--
-- Name: staff staff_google_sub_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.staff
    ADD CONSTRAINT staff_google_sub_key UNIQUE (google_sub);


--
-- Name: staff staff_phone_number_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.staff
    ADD CONSTRAINT staff_phone_number_key UNIQUE (phone_number);


--
-- Name: staff staff_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.staff
    ADD CONSTRAINT staff_pkey PRIMARY KEY (staff_id);


--
-- Name: staff staff_staff_code_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.staff
    ADD CONSTRAINT staff_staff_code_key UNIQUE (staff_code);


--
-- Name: support_point_history support_point_history_idempotency_key_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.support_point_history
    ADD CONSTRAINT support_point_history_idempotency_key_key UNIQUE (idempotency_key);


--
-- Name: support_point_history support_point_history_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.support_point_history
    ADD CONSTRAINT support_point_history_pkey PRIMARY KEY (support_point_history_id);


--
-- Name: supporter_performance supporter_performance_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.supporter_performance
    ADD CONSTRAINT supporter_performance_pkey PRIMARY KEY (supporter_user_id);


--
-- Name: system_activity_log system_activity_log_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.system_activity_log
    ADD CONSTRAINT system_activity_log_pkey PRIMARY KEY (activity_log_id);


--
-- Name: evidence_attachment uq_evidence_attachment_sort_order; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.evidence_attachment
    ADD CONSTRAINT uq_evidence_attachment_sort_order UNIQUE (evidence_id, sort_order);


--
-- Name: evidence uq_evidence_group_version; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.evidence
    ADD CONSTRAINT uq_evidence_group_version UNIQUE (evidence_group_id, version_number);


--
-- Name: violation_behavior violation_behavior_behavior_code_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.violation_behavior
    ADD CONSTRAINT violation_behavior_behavior_code_key UNIQUE (behavior_code);


--
-- Name: violation_behavior violation_behavior_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.violation_behavior
    ADD CONSTRAINT violation_behavior_pkey PRIMARY KEY (behavior_id);


--
-- Name: violation_record violation_record_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.violation_record
    ADD CONSTRAINT violation_record_pkey PRIMARY KEY (violation_record_id);


--
-- Name: ix_activity_created_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_activity_created_at ON public.system_activity_log USING btree (created_at DESC);


--
-- Name: ix_activity_entity; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_activity_entity ON public.system_activity_log USING btree (entity_type, entity_id, created_at DESC);


--
-- Name: ix_ai_analysis_review_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_ai_analysis_review_status ON public.ai_analysis_result USING btree (review_status, created_at);


--
-- Name: ix_ai_chat_user_session; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_ai_chat_user_session ON public.ai_chat_log USING btree (user_id, session_key, created_at);


--
-- Name: ix_app_user_address_codes; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_app_user_address_codes ON public.app_user USING btree (province_code, commune_code, user_type, status);


--
-- Name: ix_app_user_available_support_location; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_app_user_available_support_location ON public.app_user USING gist (support_location) WHERE ((is_available_for_support = true) AND (support_location IS NOT NULL));


--
-- Name: ix_auth_token_active_expiry; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_auth_token_active_expiry ON public.auth_token USING btree (expires_at) WHERE (used_at IS NULL);


--
-- Name: ix_checkpoint_expires_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_checkpoint_expires_at ON public.checkpoint USING btree (expires_at);


--
-- Name: ix_checkpoint_location; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_checkpoint_location ON public.checkpoint USING gist (location);


--
-- Name: ix_checkpoint_status_risk; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_checkpoint_status_risk ON public.checkpoint USING btree (status, risk_level);


--
-- Name: ix_checkpoint_visibility_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_checkpoint_visibility_status ON public.checkpoint USING btree (visibility, status);


--
-- Name: ix_circle_member_user_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_circle_member_user_status ON public.safety_circle_member USING btree (member_user_id, status);


--
-- Name: ix_circle_owner; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_circle_owner ON public.safety_circle USING btree (owner_user_id);


--
-- Name: ix_comment_checkpoint; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_comment_checkpoint ON public.comment USING btree (checkpoint_id, created_at DESC);


--
-- Name: ix_comment_route; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_comment_route ON public.comment USING btree (route_id, created_at DESC);


--
-- Name: ix_comment_zone; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_comment_zone ON public.comment USING btree (zone_id, created_at DESC);


--
-- Name: ix_contact_owner_priority; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_contact_owner_priority ON public.contact USING btree (owner_user_id, priority_order);


--
-- Name: ix_cred_history_user_created; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_cred_history_user_created ON public.credibility_history USING btree (user_id, created_at DESC);


--
-- Name: ix_ekyc_user_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_ekyc_user_status ON public.ekyc_verification USING btree (app_user_id, status);


--
-- Name: ix_evidence_attachment_evidence; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_evidence_attachment_evidence ON public.evidence_attachment USING btree (evidence_id, sort_order);


--
-- Name: ix_evidence_deleted_retention; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_evidence_deleted_retention ON public.evidence USING btree (deleted_at) WHERE (deleted_at IS NOT NULL);


--
-- Name: ix_evidence_hidden_retention; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_evidence_hidden_retention ON public.evidence USING btree (hidden_at) WHERE (((version_status)::text = 'HIDDEN'::text) AND (deleted_at IS NULL));


--
-- Name: ix_evidence_owner; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_evidence_owner ON public.evidence USING btree (owner_user_id, created_at DESC);


--
-- Name: ix_evidence_sos; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_evidence_sos ON public.evidence USING btree (sos_request_id);


--
-- Name: ix_login_device_active_push; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_login_device_active_push ON public.login_device USING btree (app_user_id) WHERE ((push_token IS NOT NULL) AND (revoked_at IS NULL));


--
-- Name: ix_login_device_staff; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_login_device_staff ON public.login_device USING btree (staff_id) WHERE (revoked_at IS NULL);


--
-- Name: ix_login_device_user; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_login_device_user ON public.login_device USING btree (app_user_id) WHERE (revoked_at IS NULL);


--
-- Name: ix_notification_created_by_staff; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_notification_created_by_staff ON public.notification USING btree (created_by_staff_id, created_at DESC) WHERE (created_by_staff_id IS NOT NULL);


--
-- Name: ix_notification_created_visible; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_notification_created_visible ON public.notification USING btree (created_by_staff_id, created_at DESC) WHERE ((created_by_staff_id IS NOT NULL) AND (is_hidden_by_creator = false));


--
-- Name: ix_notification_expiry; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_notification_expiry ON public.notification USING btree (expires_at);


--
-- Name: ix_notification_scheduled_due; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_notification_scheduled_due ON public.notification USING btree (lifecycle_status, scheduled_at) WHERE ((lifecycle_status)::text = 'scheduled'::text);


--
-- Name: ix_recipient_app_unread; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_recipient_app_unread ON public.notification_recipient USING btree (app_user_id) WHERE ((read_at IS NULL) AND (is_hidden = false));


--
-- Name: ix_recipient_staff_unread; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_recipient_staff_unread ON public.notification_recipient USING btree (staff_id) WHERE ((read_at IS NULL) AND (is_hidden = false));


--
-- Name: ix_report_sos; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_report_sos ON public.report USING btree (sos_request_id, created_at DESC, report_id DESC) WHERE (sos_request_id IS NOT NULL);


--
-- Name: ix_report_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_report_status ON public.report USING btree (status, created_at);


--
-- Name: ix_rescue_sos_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_rescue_sos_status ON public.rescue_request USING btree (sos_request_id, status);


--
-- Name: ix_rescue_supporter_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_rescue_supporter_status ON public.rescue_request USING btree (supporter_user_id, status);


--
-- Name: ix_restore_request_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_restore_request_status ON public.point_restore_request USING btree (status, created_at);


--
-- Name: ix_route_active_expiry; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_route_active_expiry ON public.dangerous_route USING btree (expires_at) WHERE ((status)::text = 'approved'::text);


--
-- Name: ix_route_geometry; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_route_geometry ON public.dangerous_route USING gist (path_geometry);


--
-- Name: ix_route_status_risk; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_route_status_risk ON public.dangerous_route USING btree (status, risk_level);


--
-- Name: ix_route_visibility_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_route_visibility_status ON public.dangerous_route USING btree (visibility, status);


--
-- Name: ix_shortcut_user_enabled; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_shortcut_user_enabled ON public.sos_shortcut USING btree (user_id) WHERE is_enabled;


--
-- Name: ix_sos_active; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_sos_active ON public.sos_request USING btree (status, triggered_at) WHERE ((status)::text = ANY ((ARRAY['pending'::character varying, 'active'::character varying])::text[]));


--
-- Name: ix_sos_last_location; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_sos_last_location ON public.sos_request USING gist (last_location);


--
-- Name: ix_sos_location; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_sos_location ON public.sos_request USING gist (location);


--
-- Name: ix_sos_requester_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_sos_requester_status ON public.sos_request USING btree (requester_user_id, status);


--
-- Name: ix_support_history_user_created; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_support_history_user_created ON public.support_point_history USING btree (supporter_user_id, created_at DESC);


--
-- Name: ix_violation_user_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_violation_user_status ON public.violation_record USING btree (user_id, status);


--
-- Name: ix_zone_active_expiry; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_zone_active_expiry ON public.danger_zone USING btree (expires_at) WHERE ((status)::text = 'approved'::text);


--
-- Name: ix_zone_geometry; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_zone_geometry ON public.danger_zone USING gist (boundary_geometry);


--
-- Name: ix_zone_status_risk; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_zone_status_risk ON public.danger_zone USING btree (status, risk_level);


--
-- Name: uq_checkpoint_client_request; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX uq_checkpoint_client_request ON public.checkpoint USING btree (client_request_id) WHERE (client_request_id IS NOT NULL);


--
-- Name: uq_evidence_attachment_one_audio; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX uq_evidence_attachment_one_audio ON public.evidence_attachment USING btree (evidence_id) WHERE ((media_type)::text = 'audio'::text);


--
-- Name: uq_evidence_one_active_version; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX uq_evidence_one_active_version ON public.evidence USING btree (evidence_group_id) WHERE ((version_status)::text = 'ACTIVE'::text);


--
-- Name: ux_credibility_check_in_user_date; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_credibility_check_in_user_date ON public.credibility_check_in USING btree (user_id, check_in_date);


--
-- Name: ux_open_rescue_assignment; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_open_rescue_assignment ON public.rescue_request USING btree (sos_request_id, supporter_user_id) WHERE ((status)::text = ANY ((ARRAY['pending'::character varying, 'accepted'::character varying, 'en_route'::character varying, 'arrived'::character varying])::text[]));


--
-- Name: ux_penalty_one_active_per_behavior; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_penalty_one_active_per_behavior ON public.penalty USING btree (behavior_id) WHERE (is_active = true);


--
-- Name: app_user trg_app_user_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_app_user_updated_at BEFORE UPDATE ON public.app_user FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: checkpoint trg_checkpoint_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_checkpoint_updated_at BEFORE UPDATE ON public.checkpoint FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: safety_circle_member trg_circle_member_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_circle_member_updated_at BEFORE UPDATE ON public.safety_circle_member FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: comment trg_comment_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_comment_updated_at BEFORE UPDATE ON public.comment FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: contact trg_contact_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_contact_updated_at BEFORE UPDATE ON public.contact FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: credibility_restriction_rule trg_cred_restriction_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_cred_restriction_updated_at BEFORE UPDATE ON public.credibility_restriction_rule FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: credibility_rule trg_cred_rule_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_cred_rule_updated_at BEFORE UPDATE ON public.credibility_rule FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: evidence_password trg_evidence_password_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_evidence_password_updated_at BEFORE UPDATE ON public.evidence_password FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: penalty trg_penalty_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_penalty_updated_at BEFORE UPDATE ON public.penalty FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: supporter_performance trg_performance_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_performance_updated_at BEFORE UPDATE ON public.supporter_performance FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: dangerous_route trg_route_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_route_updated_at BEFORE UPDATE ON public.dangerous_route FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: safety_circle trg_safety_circle_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_safety_circle_updated_at BEFORE UPDATE ON public.safety_circle FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: sos_shortcut trg_shortcut_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_shortcut_updated_at BEFORE UPDATE ON public.sos_shortcut FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: staff trg_staff_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_staff_updated_at BEFORE UPDATE ON public.staff FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: danger_zone trg_zone_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_zone_updated_at BEFORE UPDATE ON public.danger_zone FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();


--
-- Name: system_activity_log fk_activity_app_actor; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.system_activity_log
    ADD CONSTRAINT fk_activity_app_actor FOREIGN KEY (actor_app_user_id) REFERENCES public.app_user(app_user_id) ON DELETE SET NULL;


--
-- Name: system_activity_log fk_activity_staff_actor; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.system_activity_log
    ADD CONSTRAINT fk_activity_staff_actor FOREIGN KEY (actor_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: ai_chat_log fk_ai_chat_user; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ai_chat_log
    ADD CONSTRAINT fk_ai_chat_user FOREIGN KEY (user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: ai_analysis_result fk_ai_checkpoint; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ai_analysis_result
    ADD CONSTRAINT fk_ai_checkpoint FOREIGN KEY (checkpoint_id) REFERENCES public.checkpoint(checkpoint_id) ON DELETE SET NULL;


--
-- Name: ai_analysis_result fk_ai_comment; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ai_analysis_result
    ADD CONSTRAINT fk_ai_comment FOREIGN KEY (comment_id) REFERENCES public.comment(comment_id) ON DELETE SET NULL;


--
-- Name: ai_analysis_result fk_ai_reviewer; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ai_analysis_result
    ADD CONSTRAINT fk_ai_reviewer FOREIGN KEY (reviewed_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: ai_analysis_result fk_ai_route; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ai_analysis_result
    ADD CONSTRAINT fk_ai_route FOREIGN KEY (route_id) REFERENCES public.dangerous_route(route_id) ON DELETE SET NULL;


--
-- Name: ai_analysis_result fk_ai_target_staff; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ai_analysis_result
    ADD CONSTRAINT fk_ai_target_staff FOREIGN KEY (target_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: ai_analysis_result fk_ai_target_user; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ai_analysis_result
    ADD CONSTRAINT fk_ai_target_user FOREIGN KEY (target_app_user_id) REFERENCES public.app_user(app_user_id) ON DELETE SET NULL;


--
-- Name: ai_analysis_result fk_ai_zone; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ai_analysis_result
    ADD CONSTRAINT fk_ai_zone FOREIGN KEY (zone_id) REFERENCES public.danger_zone(zone_id) ON DELETE SET NULL;


--
-- Name: auth_token fk_auth_token_staff; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.auth_token
    ADD CONSTRAINT fk_auth_token_staff FOREIGN KEY (staff_id) REFERENCES public.staff(staff_id) ON DELETE CASCADE;


--
-- Name: auth_token fk_auth_token_user; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.auth_token
    ADD CONSTRAINT fk_auth_token_user FOREIGN KEY (app_user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: checkpoint fk_checkpoint_reviewer; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.checkpoint
    ADD CONSTRAINT fk_checkpoint_reviewer FOREIGN KEY (reviewed_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: checkpoint fk_checkpoint_staff_creator; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.checkpoint
    ADD CONSTRAINT fk_checkpoint_staff_creator FOREIGN KEY (created_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: checkpoint fk_checkpoint_user_creator; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.checkpoint
    ADD CONSTRAINT fk_checkpoint_user_creator FOREIGN KEY (created_by_app_user_id) REFERENCES public.app_user(app_user_id) ON DELETE SET NULL;


--
-- Name: safety_circle_member fk_circle_member_circle; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.safety_circle_member
    ADD CONSTRAINT fk_circle_member_circle FOREIGN KEY (circle_id) REFERENCES public.safety_circle(circle_id) ON DELETE CASCADE;


--
-- Name: safety_circle_member fk_circle_member_user; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.safety_circle_member
    ADD CONSTRAINT fk_circle_member_user FOREIGN KEY (member_user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: safety_circle fk_circle_owner; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.safety_circle
    ADD CONSTRAINT fk_circle_owner FOREIGN KEY (owner_user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: comment fk_comment_author; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.comment
    ADD CONSTRAINT fk_comment_author FOREIGN KEY (author_user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: comment fk_comment_checkpoint; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.comment
    ADD CONSTRAINT fk_comment_checkpoint FOREIGN KEY (checkpoint_id) REFERENCES public.checkpoint(checkpoint_id) ON DELETE CASCADE;


--
-- Name: comment fk_comment_parent; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.comment
    ADD CONSTRAINT fk_comment_parent FOREIGN KEY (parent_comment_id) REFERENCES public.comment(comment_id) ON DELETE CASCADE;


--
-- Name: comment fk_comment_route; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.comment
    ADD CONSTRAINT fk_comment_route FOREIGN KEY (route_id) REFERENCES public.dangerous_route(route_id) ON DELETE CASCADE;


--
-- Name: comment fk_comment_zone; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.comment
    ADD CONSTRAINT fk_comment_zone FOREIGN KEY (zone_id) REFERENCES public.danger_zone(zone_id) ON DELETE CASCADE;


--
-- Name: contact fk_contact_linked_user; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.contact
    ADD CONSTRAINT fk_contact_linked_user FOREIGN KEY (linked_user_id) REFERENCES public.app_user(app_user_id) ON DELETE SET NULL;


--
-- Name: contact fk_contact_owner; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.contact
    ADD CONSTRAINT fk_contact_owner FOREIGN KEY (owner_user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: credibility_history fk_cred_history_rule; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.credibility_history
    ADD CONSTRAINT fk_cred_history_rule FOREIGN KEY (rule_id) REFERENCES public.credibility_rule(rule_id) ON DELETE SET NULL;


--
-- Name: credibility_history fk_cred_history_user; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.credibility_history
    ADD CONSTRAINT fk_cred_history_user FOREIGN KEY (user_id) REFERENCES public.app_user(app_user_id) ON DELETE RESTRICT;


--
-- Name: credibility_history fk_cred_history_violation; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.credibility_history
    ADD CONSTRAINT fk_cred_history_violation FOREIGN KEY (violation_record_id) REFERENCES public.violation_record(violation_record_id) ON DELETE SET NULL;


--
-- Name: credibility_rule fk_cred_rule_creator; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.credibility_rule
    ADD CONSTRAINT fk_cred_rule_creator FOREIGN KEY (created_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE RESTRICT;


--
-- Name: credibility_check_in fk_credibility_check_in_user; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.credibility_check_in
    ADD CONSTRAINT fk_credibility_check_in_user FOREIGN KEY (user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: ekyc_verification fk_ekyc_reviewer; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ekyc_verification
    ADD CONSTRAINT fk_ekyc_reviewer FOREIGN KEY (reviewed_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: ekyc_verification fk_ekyc_user; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ekyc_verification
    ADD CONSTRAINT fk_ekyc_user FOREIGN KEY (app_user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: evidence_attachment fk_evidence_attachment_evidence; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.evidence_attachment
    ADD CONSTRAINT fk_evidence_attachment_evidence FOREIGN KEY (evidence_id) REFERENCES public.evidence(evidence_id) ON DELETE CASCADE;


--
-- Name: evidence fk_evidence_owner; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.evidence
    ADD CONSTRAINT fk_evidence_owner FOREIGN KEY (owner_user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: evidence_password fk_evidence_password_user; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.evidence_password
    ADD CONSTRAINT fk_evidence_password_user FOREIGN KEY (user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: evidence fk_evidence_sos; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.evidence
    ADD CONSTRAINT fk_evidence_sos FOREIGN KEY (sos_request_id) REFERENCES public.sos_request(sos_request_id) ON DELETE SET NULL;


--
-- Name: sos_extension_device fk_extension_owner; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.sos_extension_device
    ADD CONSTRAINT fk_extension_owner FOREIGN KEY (owner_user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: login_device fk_login_device_staff; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.login_device
    ADD CONSTRAINT fk_login_device_staff FOREIGN KEY (staff_id) REFERENCES public.staff(staff_id) ON DELETE CASCADE;


--
-- Name: login_device fk_login_device_user; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.login_device
    ADD CONSTRAINT fk_login_device_user FOREIGN KEY (app_user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: notification fk_notification_app_creator; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.notification
    ADD CONSTRAINT fk_notification_app_creator FOREIGN KEY (created_by_app_user_id) REFERENCES public.app_user(app_user_id) ON DELETE SET NULL;


--
-- Name: notification fk_notification_staff_creator; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.notification
    ADD CONSTRAINT fk_notification_staff_creator FOREIGN KEY (created_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: penalty fk_penalty_behavior; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.penalty
    ADD CONSTRAINT fk_penalty_behavior FOREIGN KEY (behavior_id) REFERENCES public.violation_behavior(behavior_id) ON DELETE RESTRICT;


--
-- Name: penalty fk_penalty_creator; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.penalty
    ADD CONSTRAINT fk_penalty_creator FOREIGN KEY (created_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE RESTRICT;


--
-- Name: supporter_performance fk_performance_supporter; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.supporter_performance
    ADD CONSTRAINT fk_performance_supporter FOREIGN KEY (supporter_user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: notification_recipient fk_recipient_app_user; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.notification_recipient
    ADD CONSTRAINT fk_recipient_app_user FOREIGN KEY (app_user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: notification_recipient fk_recipient_notification; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.notification_recipient
    ADD CONSTRAINT fk_recipient_notification FOREIGN KEY (notification_id) REFERENCES public.notification(notification_id) ON DELETE CASCADE;


--
-- Name: notification_recipient fk_recipient_staff; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.notification_recipient
    ADD CONSTRAINT fk_recipient_staff FOREIGN KEY (staff_id) REFERENCES public.staff(staff_id) ON DELETE CASCADE;


--
-- Name: report fk_report_checkpoint; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.report
    ADD CONSTRAINT fk_report_checkpoint FOREIGN KEY (checkpoint_id) REFERENCES public.checkpoint(checkpoint_id) ON DELETE CASCADE;


--
-- Name: report fk_report_comment; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.report
    ADD CONSTRAINT fk_report_comment FOREIGN KEY (comment_id) REFERENCES public.comment(comment_id) ON DELETE CASCADE;


--
-- Name: report fk_report_reviewer; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.report
    ADD CONSTRAINT fk_report_reviewer FOREIGN KEY (reviewed_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: report fk_report_route; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.report
    ADD CONSTRAINT fk_report_route FOREIGN KEY (route_id) REFERENCES public.dangerous_route(route_id) ON DELETE CASCADE;


--
-- Name: report fk_report_sos; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.report
    ADD CONSTRAINT fk_report_sos FOREIGN KEY (sos_request_id) REFERENCES public.sos_request(sos_request_id) ON DELETE CASCADE;


--
-- Name: report fk_report_zone; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.report
    ADD CONSTRAINT fk_report_zone FOREIGN KEY (zone_id) REFERENCES public.danger_zone(zone_id) ON DELETE CASCADE;


--
-- Name: report fk_reported_staff; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.report
    ADD CONSTRAINT fk_reported_staff FOREIGN KEY (reported_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: report fk_reported_user; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.report
    ADD CONSTRAINT fk_reported_user FOREIGN KEY (reported_app_user_id) REFERENCES public.app_user(app_user_id) ON DELETE SET NULL;


--
-- Name: report fk_reporter; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.report
    ADD CONSTRAINT fk_reporter FOREIGN KEY (reporter_user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: rescue_request fk_rescue_dispatcher; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.rescue_request
    ADD CONSTRAINT fk_rescue_dispatcher FOREIGN KEY (dispatcher_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: rescue_request fk_rescue_sos; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.rescue_request
    ADD CONSTRAINT fk_rescue_sos FOREIGN KEY (sos_request_id) REFERENCES public.sos_request(sos_request_id) ON DELETE CASCADE;


--
-- Name: rescue_request fk_rescue_supporter; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.rescue_request
    ADD CONSTRAINT fk_rescue_supporter FOREIGN KEY (supporter_user_id) REFERENCES public.app_user(app_user_id) ON DELETE RESTRICT;


--
-- Name: point_restore_request fk_restore_cred_history; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.point_restore_request
    ADD CONSTRAINT fk_restore_cred_history FOREIGN KEY (credibility_history_id) REFERENCES public.credibility_history(history_id) ON DELETE RESTRICT;


--
-- Name: point_restore_request fk_restore_requester; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.point_restore_request
    ADD CONSTRAINT fk_restore_requester FOREIGN KEY (requester_user_id) REFERENCES public.app_user(app_user_id) ON DELETE RESTRICT;


--
-- Name: point_restore_request fk_restore_reviewer; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.point_restore_request
    ADD CONSTRAINT fk_restore_reviewer FOREIGN KEY (reviewed_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: point_restore_request fk_restore_support_history; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.point_restore_request
    ADD CONSTRAINT fk_restore_support_history FOREIGN KEY (support_point_history_id) REFERENCES public.support_point_history(support_point_history_id) ON DELETE RESTRICT;


--
-- Name: credibility_restriction_rule fk_restriction_updater; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.credibility_restriction_rule
    ADD CONSTRAINT fk_restriction_updater FOREIGN KEY (updated_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE RESTRICT;


--
-- Name: dangerous_route fk_route_reviewer; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.dangerous_route
    ADD CONSTRAINT fk_route_reviewer FOREIGN KEY (reviewed_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: dangerous_route fk_route_staff_creator; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.dangerous_route
    ADD CONSTRAINT fk_route_staff_creator FOREIGN KEY (created_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: dangerous_route fk_route_user_creator; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.dangerous_route
    ADD CONSTRAINT fk_route_user_creator FOREIGN KEY (created_by_app_user_id) REFERENCES public.app_user(app_user_id) ON DELETE SET NULL;


--
-- Name: sos_shortcut fk_shortcut_user; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.sos_shortcut
    ADD CONSTRAINT fk_shortcut_user FOREIGN KEY (user_id) REFERENCES public.app_user(app_user_id) ON DELETE CASCADE;


--
-- Name: sos_request fk_sos_extension; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.sos_request
    ADD CONSTRAINT fk_sos_extension FOREIGN KEY (extension_device_id) REFERENCES public.sos_extension_device(extension_device_id) ON DELETE SET NULL;


--
-- Name: sos_request fk_sos_requester; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.sos_request
    ADD CONSTRAINT fk_sos_requester FOREIGN KEY (requester_user_id) REFERENCES public.app_user(app_user_id) ON DELETE RESTRICT;


--
-- Name: sos_request fk_sos_shortcut; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.sos_request
    ADD CONSTRAINT fk_sos_shortcut FOREIGN KEY (shortcut_id) REFERENCES public.sos_shortcut(shortcut_id) ON DELETE SET NULL;


--
-- Name: staff fk_staff_created_by; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.staff
    ADD CONSTRAINT fk_staff_created_by FOREIGN KEY (created_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: support_point_history fk_support_history_approver; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.support_point_history
    ADD CONSTRAINT fk_support_history_approver FOREIGN KEY (approved_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- Name: support_point_history fk_support_history_rescue; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.support_point_history
    ADD CONSTRAINT fk_support_history_rescue FOREIGN KEY (rescue_request_id) REFERENCES public.rescue_request(rescue_request_id) ON DELETE SET NULL;


--
-- Name: support_point_history fk_support_history_supporter; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.support_point_history
    ADD CONSTRAINT fk_support_history_supporter FOREIGN KEY (supporter_user_id) REFERENCES public.app_user(app_user_id) ON DELETE RESTRICT;


--
-- Name: violation_record fk_violation_behavior; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.violation_record
    ADD CONSTRAINT fk_violation_behavior FOREIGN KEY (behavior_id) REFERENCES public.violation_behavior(behavior_id) ON DELETE RESTRICT;


--
-- Name: violation_record fk_violation_handler; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.violation_record
    ADD CONSTRAINT fk_violation_handler FOREIGN KEY (handled_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE RESTRICT;


--
-- Name: violation_record fk_violation_penalty; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.violation_record
    ADD CONSTRAINT fk_violation_penalty FOREIGN KEY (penalty_id) REFERENCES public.penalty(penalty_id) ON DELETE RESTRICT;


--
-- Name: violation_record fk_violation_report; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.violation_record
    ADD CONSTRAINT fk_violation_report FOREIGN KEY (source_report_id) REFERENCES public.report(report_id) ON DELETE SET NULL;


--
-- Name: violation_record fk_violation_user; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.violation_record
    ADD CONSTRAINT fk_violation_user FOREIGN KEY (user_id) REFERENCES public.app_user(app_user_id) ON DELETE RESTRICT;


--
-- Name: danger_zone_checkpoint fk_zone_checkpoint_checkpoint; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.danger_zone_checkpoint
    ADD CONSTRAINT fk_zone_checkpoint_checkpoint FOREIGN KEY (checkpoint_id) REFERENCES public.checkpoint(checkpoint_id) ON DELETE CASCADE;


--
-- Name: danger_zone_checkpoint fk_zone_checkpoint_zone; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.danger_zone_checkpoint
    ADD CONSTRAINT fk_zone_checkpoint_zone FOREIGN KEY (danger_zone_id) REFERENCES public.danger_zone(zone_id) ON DELETE CASCADE;


--
-- Name: danger_zone fk_zone_creator; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.danger_zone
    ADD CONSTRAINT fk_zone_creator FOREIGN KEY (created_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE SET NULL;


--
-- PostgreSQL database dump complete
--

\unrestrict FyiQeVzlo6MsofEteGXRRnV7f5sZggffykma1ZSHX83nTLoPi2Ryvtc6kXaw4By

