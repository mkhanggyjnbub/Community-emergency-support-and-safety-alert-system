-- Community Emergency Support and Safety Alert System
-- Production migration for Neon PostgreSQL
-- Consolidated from the current DbContext and every legacy SQL migration in Database/.
-- Run this file once against an empty Neon database.

BEGIN;

CREATE EXTENSION IF NOT EXISTS postgis;

-- PostgreSQL 18/Neon provides uuidv7(). The fallback keeps this migration
-- usable on Neon projects that expose pg_uuidv7 through pgcrypto.
DO $$
BEGIN
    IF to_regprocedure('uuidv7()') IS NULL THEN
        IF to_regprocedure('gen_random_uuid()') IS NULL THEN
            CREATE EXTENSION IF NOT EXISTS pgcrypto;
        END IF;
        CREATE OR REPLACE FUNCTION public.uuidv7()
        RETURNS uuid
        LANGUAGE SQL
        VOLATILE
        AS $fn$
            WITH values AS (
                SELECT
                    lpad(to_hex((extract(epoch FROM clock_timestamp()) * 1000)::bigint), 12, '0') AS timestamp_hex,
                    replace(gen_random_uuid()::text, '-', '') AS random_hex
            )
            SELECT (
                substr(timestamp_hex, 1, 12) ||
                '7' || substr(random_hex, 14, 3) ||
                '8' || substr(random_hex, 18, 15)
            )::uuid
            FROM values;
        $fn$;
    END IF;
END $$;

CREATE OR REPLACE FUNCTION public.set_updated_at()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    NEW.updated_at = clock_timestamp();
    RETURN NEW;
END;
$$;

-- 1. Accounts and authentication
CREATE TABLE app_user (
    app_user_id uuid PRIMARY KEY DEFAULT uuidv7(),
    connection_code varchar(100) NOT NULL UNIQUE,
    user_type varchar(30) NOT NULL CHECK (user_type IN ('Customer', 'Supporter')),
    credibility_score integer NOT NULL DEFAULT 100,
    date_of_birth date,
    gender varchar(20),
    address text,
    province_code varchar(2),
    commune_code varchar(5),
    supporter_status varchar(30) CHECK (supporter_status IN (
        'pending', 'active', 'probation', 'demotion_pending',
        'suspended', 'inactive', 'demoted'
    )),
    supporter_suspended_until timestamptz,
    is_available_for_support boolean NOT NULL DEFAULT false,
    support_location geometry(Point, 4326),
    support_location_captured_at timestamptz,
    email varchar(254) NOT NULL UNIQUE,
    phone_number varchar(20) UNIQUE,
    full_name varchar(150) NOT NULL,
    avatar_url varchar(2048),
    status varchar(30) NOT NULL DEFAULT 'pending' CHECK (status IN ('pending', 'active', 'suspended', 'deleted')),
    suspended_from timestamptz,
    suspended_until timestamptz,
    suspension_is_permanent boolean NOT NULL DEFAULT false,
    email_verified_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    password_hash varchar(60),
    google_sub varchar(255) UNIQUE,
    content_template text NOT NULL DEFAULT '',
    countdown_seconds integer NOT NULL DEFAULT 5 CHECK (countdown_seconds >= 0),
    auto_record_evidence boolean NOT NULL DEFAULT false,
    notify_contacts boolean NOT NULL DEFAULT true,
    notify_safety_circle boolean NOT NULL DEFAULT false,
    use_contact_settings boolean NOT NULL DEFAULT true,
    sos_settings_updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT ck_app_user_auth CHECK (password_hash IS NOT NULL OR google_sub IS NOT NULL),
    CONSTRAINT ck_app_user_credibility_score CHECK (credibility_score BETWEEN 0 AND 100),
    CONSTRAINT ck_app_user_address_codes CHECK (
        (province_code IS NULL AND commune_code IS NULL)
        OR (province_code ~ '^[0-9]{2}$' AND commune_code ~ '^[0-9]{5}$')
    ),
    CONSTRAINT ck_app_user_supporter_status CHECK (
        (user_type = 'Supporter' AND supporter_status IN (
            'pending', 'active', 'probation', 'demotion_pending',
            'suspended', 'inactive'
        ))
        OR (user_type = 'Customer' AND (supporter_status IS NULL OR supporter_status = 'demoted'))
    ),
    CONSTRAINT ck_app_user_support_availability CHECK (user_type = 'Supporter' OR is_available_for_support = false)
);

COMMENT ON COLUMN app_user.notify_contacts IS
    'Whether the main SOS flow publishes notifications to active Supporters and Dispatchers.';
COMMENT ON COLUMN app_user.notify_safety_circle IS
    'Whether the main SOS flow notifies accepted Safety Circle participants.';
COMMENT ON COLUMN app_user.use_contact_settings IS
    'Whether the main SOS flow uses SMS and call channels configured in Contact Setting.';

CREATE TABLE staff (
    staff_id uuid PRIMARY KEY DEFAULT uuidv7(),
    staff_code varchar(100) NOT NULL UNIQUE,
    position varchar(25) NOT NULL CHECK (position IN ('Dispatcher', 'MapModerator', 'Administrator')),
    assigned_area text,
    created_by_staff_id uuid,
    must_change_password boolean NOT NULL DEFAULT true,
    email varchar(254) NOT NULL UNIQUE,
    phone_number varchar(20) UNIQUE,
    full_name varchar(150) NOT NULL,
    avatar_url varchar(2048),
    status varchar(30) NOT NULL DEFAULT 'pending' CHECK (status IN ('pending', 'active', 'suspended', 'deleted')),
    email_verified_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    password_hash varchar(60),
    google_sub varchar(255) UNIQUE,
    CONSTRAINT ck_staff_auth CHECK (password_hash IS NOT NULL OR google_sub IS NOT NULL)
);

CREATE TABLE auth_token (
    token_id uuid PRIMARY KEY DEFAULT uuidv7(),
    app_user_id uuid,
    staff_id uuid,
    context_id uuid,
    purpose varchar(30) NOT NULL,
    token_hash varchar(64) NOT NULL UNIQUE,
    expires_at timestamptz NOT NULL,
    used_at timestamptz,
    attempt_count integer NOT NULL DEFAULT 0 CHECK (attempt_count >= 0),
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT auth_token_purpose_check CHECK (purpose IN (
        'ACCESS_TOKEN', 'REFRESH_TOKEN', 'email_verification', 'password_reset',
        'evidence_recovery', 'evidence_access_approval', 'otp'
    )),
    CONSTRAINT ck_auth_token_owner CHECK ((app_user_id IS NOT NULL) <> (staff_id IS NOT NULL))
);

CREATE TABLE login_device (
    login_device_id uuid PRIMARY KEY DEFAULT uuidv7(),
    app_user_id uuid,
    staff_id uuid,
    device_identifier text NOT NULL,
    device_name varchar(150),
    platform varchar(20) NOT NULL CHECK (platform IN ('web', 'android', 'ios')),
    refresh_token_hash varchar(64) NOT NULL UNIQUE,
    ip_address inet,
    last_seen_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    expires_at timestamptz NOT NULL,
    revoked_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    push_token varchar(4096),
    push_token_updated_at timestamptz,
    CONSTRAINT ck_login_device_owner CHECK ((app_user_id IS NOT NULL) <> (staff_id IS NOT NULL))
);

CREATE TABLE supporter_presence (
    presence_id uuid PRIMARY KEY DEFAULT uuidv7(),
    supporter_user_id uuid NOT NULL,
    connection_id varchar(200) NOT NULL,
    connected_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    last_heartbeat_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    disconnected_at timestamptz
);

COMMENT ON TABLE supporter_presence IS
    'SignalR reachability leases for Supporters. Presence never changes rescue assignment status.';

CREATE TABLE ekyc_verification (
    verification_id uuid PRIMARY KEY DEFAULT uuidv7(),
    app_user_id uuid NOT NULL,
    provider_reference varchar(255),
    status varchar(30) NOT NULL CHECK (status IN ('pending', 'processing', 'approved', 'rejected')),
    document_reference text,
    document_fingerprint bytea,
    submitted_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    reviewed_at timestamptz,
    reviewed_by_staff_id uuid,
    rejection_reason text
);

-- Supporter application history
CREATE TABLE public.supporter_registration (
    registration_id uuid PRIMARY KEY DEFAULT uuidv7(),
    app_user_id uuid NOT NULL,
    status varchar(30) NOT NULL DEFAULT 'pending',
    reason text,
    submitted_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    reviewed_at timestamptz,
    reviewed_by_staff_id uuid,
    rejection_reason text,
    application_type varchar(30) NOT NULL DEFAULT 'initial',
    demotion_event_id uuid,
    support_points_at_submission integer,
    credibility_score_at_submission integer,
    review_note text,

    CONSTRAINT fk_supporter_registration_user
        FOREIGN KEY (app_user_id) REFERENCES public.app_user(app_user_id) ON DELETE RESTRICT,
    CONSTRAINT fk_supporter_registration_reviewer
        FOREIGN KEY (reviewed_by_staff_id) REFERENCES public.staff(staff_id) ON DELETE RESTRICT,
    CONSTRAINT ck_supporter_registration_status
        CHECK (status IN ('pending', 'approved', 'rejected')),
    CONSTRAINT ck_supporter_registration_reason
        CHECK (reason IS NULL OR char_length(btrim(reason)) BETWEEN 1 AND 1000),
    CONSTRAINT ck_supporter_registration_review
        CHECK (
            (status = 'pending' AND reviewed_at IS NULL AND reviewed_by_staff_id IS NULL AND rejection_reason IS NULL)
            OR
            (status = 'approved' AND reviewed_at IS NOT NULL AND reviewed_by_staff_id IS NOT NULL AND rejection_reason IS NULL)
            OR
            (status = 'rejected' AND reviewed_at IS NOT NULL AND reviewed_by_staff_id IS NOT NULL
                AND rejection_reason IS NOT NULL AND char_length(btrim(rejection_reason)) BETWEEN 1 AND 1000)
        ),
    CONSTRAINT ck_supporter_registration_review_time
        CHECK (reviewed_at IS NULL OR reviewed_at >= submitted_at),
    CONSTRAINT ck_supporter_registration_type
        CHECK (application_type IN ('initial', 'reinstatement')),
    CONSTRAINT ck_supporter_registration_demotion_event CHECK (
        (application_type = 'initial' AND demotion_event_id IS NULL)
        OR (application_type = 'reinstatement' AND demotion_event_id IS NOT NULL)
    ),
    CONSTRAINT ck_supporter_registration_point_snapshots CHECK (
        (support_points_at_submission IS NULL OR support_points_at_submission BETWEEN 0 AND 100)
        AND (credibility_score_at_submission IS NULL OR credibility_score_at_submission BETWEEN 0 AND 100)
    ),
    CONSTRAINT ck_supporter_registration_review_note CHECK (
        review_note IS NULL OR char_length(btrim(review_note)) BETWEEN 1 AND 1000
    )
);

-- Enforce the pending limit even when two requests arrive concurrently.
CREATE UNIQUE INDEX ux_supporter_registration_pending_user
    ON public.supporter_registration (app_user_id)
    WHERE status = 'pending';

CREATE INDEX ix_supporter_registration_user_submitted
    ON public.supporter_registration (app_user_id, submitted_at DESC, registration_id DESC);

CREATE INDEX ix_supporter_registration_status_submitted
    ON public.supporter_registration (status, submitted_at, registration_id);

COMMENT ON TABLE public.supporter_registration IS
    'Supporter application history. Role promotion and approval must be performed in one application transaction.';
COMMENT ON COLUMN public.supporter_registration.reason IS
    'Optional application motivation, up to 1000 trimmed characters. No identity images or biometric data.';
COMMENT ON COLUMN public.supporter_registration.reviewed_by_staff_id IS
    'Staff who approved/rejected the application. Authorization is enforced by the application, not by this FK.';


-- 2. Safety circle and contacts
CREATE TABLE safety_circle (
    circle_id uuid PRIMARY KEY DEFAULT uuidv7(),
    owner_user_id uuid NOT NULL,
    circle_name varchar(150) NOT NULL,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp()
);

CREATE TABLE safety_circle_member (
    circle_member_id uuid PRIMARY KEY DEFAULT uuidv7(),
    circle_id uuid NOT NULL,
    member_user_id uuid NOT NULL,
    evocative_name varchar(150),
    status varchar(30) NOT NULL CHECK (status IN ('invited', 'accepted', 'declined', 'removed')),
    location_sharing_consent boolean NOT NULL DEFAULT false,
    invited_at timestamptz,
    joined_at timestamptz,
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    UNIQUE (circle_id, member_user_id)
);

CREATE TABLE contact (
    contact_id uuid PRIMARY KEY DEFAULT uuidv7(),
    owner_user_id uuid NOT NULL,
    linked_user_id uuid,
    contact_name varchar(150) NOT NULL,
    phone_number varchar(20),
    email varchar(254),
    notify_on_sos boolean NOT NULL DEFAULT true,
    sms_enabled boolean NOT NULL DEFAULT false,
    call_enabled boolean NOT NULL DEFAULT false,
    share_location boolean NOT NULL DEFAULT true,
    priority_order integer NOT NULL DEFAULT 0 CHECK (priority_order >= 0),
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp()
);

-- 3. SOS and rescue
CREATE TABLE sos_shortcut (
    shortcut_id uuid PRIMARY KEY DEFAULT uuidv7(),
    user_id uuid NOT NULL,
    shortcut_name varchar(150) NOT NULL,
    content_template text,
    countdown_seconds integer CHECK (countdown_seconds >= 0),
    auto_record_evidence boolean,
    notify_contacts boolean,
    notify_safety_circle boolean,
    use_contact_settings boolean,
    is_enabled boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp()
);

COMMENT ON COLUMN sos_shortcut.notify_contacts IS
    'Whether this shortcut publishes an SOS notification to active Supporters and Dispatchers; NULL inherits the main SOS setting.';
COMMENT ON COLUMN sos_shortcut.notify_safety_circle IS
    'Whether this shortcut notifies accepted Safety Circle participants; NULL inherits the main SOS setting.';
COMMENT ON COLUMN sos_shortcut.use_contact_settings IS
    'Whether this shortcut uses SMS and call channels configured in Contact Setting; NULL inherits the main SOS setting.';

CREATE TABLE sos_extension_device (
    extension_device_id uuid PRIMARY KEY DEFAULT uuidv7(),
    owner_user_id uuid NOT NULL,
    device_serial varchar(100) NOT NULL UNIQUE,
    device_name varchar(150) NOT NULL,
    status varchar(30) NOT NULL CHECK (status IN ('paired', 'disconnected', 'revoked')),
    paired_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    last_connected_at timestamptz,
    revoked_at timestamptz
);

CREATE TABLE sos_request (
    sos_request_id uuid PRIMARY KEY DEFAULT uuidv7(),
    requester_user_id uuid NOT NULL,
    shortcut_id uuid,
    extension_device_id uuid,
    message_snapshot text NOT NULL,
    settings_snapshot jsonb NOT NULL,
    location geometry(Point, 4326) NOT NULL,
    location_captured_at timestamptz NOT NULL,
    location_accuracy_m numeric(10,2) CHECK (location_accuracy_m IS NULL OR location_accuracy_m >= 0),
    danger_level varchar(30) NOT NULL CHECK (danger_level IN ('low', 'medium', 'high', 'critical')),
    status varchar(30) NOT NULL DEFAULT 'pending',
    triggered_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    closed_at timestamptz,
    close_reason_code varchar(30),
    close_reason_detail text,
    last_location geometry(Point, 4326),
    last_location_captured_at timestamptz,
    CONSTRAINT sos_request_status_check CHECK (
        status IN ('pending', 'active', 'pending_confirmation', 'resolved', 'cancelled', 'false_alarm')
    ),
    CONSTRAINT ck_sos_close_reason_code CHECK (
        close_reason_code IS NULL OR close_reason_code IN ('safe', 'accidental', 'other')
    ),
    CONSTRAINT ck_sos_close_reason_detail CHECK (
        close_reason_code IS DISTINCT FROM 'other'
        OR NULLIF(btrim(close_reason_detail), '') IS NOT NULL
    )
);

CREATE TABLE rescue_request (
    rescue_request_id uuid PRIMARY KEY DEFAULT uuidv7(),
    sos_request_id uuid NOT NULL,
    supporter_user_id uuid NOT NULL,
    dispatcher_staff_id uuid,
    additional_rescue_request_id uuid,
    status varchar(30) NOT NULL DEFAULT 'pending',
    assigned_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    responded_at timestamptz,
    completed_at timestamptz,
    cancel_reason text,
    cancelled_at timestamptz,
    completion_image_url varchar(2048),
    completion_submitted_at timestamptz,
    reward_review_status varchar(20),
    reviewed_at timestamptz,
    review_note text,
    CONSTRAINT rescue_request_status_check CHECK (
        status IN (
            'pending', 'accepted', 'en_route', 'arrived', 'reserved',
            'pending_review', 'completed', 'rejected', 'declined', 'cancelled'
        )
    ),
    CONSTRAINT rescue_request_reward_review_status_check CHECK (
        reward_review_status IS NULL OR reward_review_status IN ('pending', 'approved', 'rejected')
    ),
    CONSTRAINT ck_rescue_cancellation_details CHECK (
        status <> 'cancelled'
        OR (NULLIF(btrim(cancel_reason), '') IS NOT NULL AND cancelled_at IS NOT NULL)
    ),
    CONSTRAINT ck_rescue_completion_submission CHECK (
        reward_review_status IS NULL
        OR (completion_image_url IS NOT NULL AND completion_submitted_at IS NOT NULL)
    ),
    CONSTRAINT ck_rescue_completion_review CHECK (
        (reward_review_status = 'pending' AND reviewed_at IS NULL)
        OR (reward_review_status IN ('approved', 'rejected') AND reviewed_at IS NOT NULL)
        OR reward_review_status IS NULL
    )
);

CREATE TABLE additional_rescue_request (
    additional_rescue_request_id uuid PRIMARY KEY DEFAULT uuidv7(),
    sos_request_id uuid NOT NULL,
    requesting_rescue_request_id uuid NOT NULL,
    requesting_supporter_user_id uuid NOT NULL,
    reason varchar(500) NOT NULL CHECK (NULLIF(btrim(reason), '') IS NOT NULL),
    requested_supporter_count integer NOT NULL CHECK (requested_supporter_count BETWEEN 1 AND 2),
    accepted_supporter_count integer NOT NULL DEFAULT 0,
    status varchar(20) NOT NULL DEFAULT 'active'
        CHECK (status IN ('active', 'fulfilled', 'expired', 'cancelled')),
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    expires_at timestamptz NOT NULL,
    fulfilled_at timestamptz,
    CONSTRAINT ck_additional_rescue_accepted_count CHECK (
        accepted_supporter_count BETWEEN 0 AND requested_supporter_count
    ),
    CONSTRAINT fk_additional_rescue_sos FOREIGN KEY (sos_request_id)
        REFERENCES sos_request(sos_request_id) ON DELETE CASCADE,
    CONSTRAINT fk_additional_rescue_requesting_rescue FOREIGN KEY (requesting_rescue_request_id)
        REFERENCES rescue_request(rescue_request_id) ON DELETE CASCADE,
    CONSTRAINT fk_additional_rescue_requesting_supporter FOREIGN KEY (requesting_supporter_user_id)
        REFERENCES app_user(app_user_id) ON DELETE RESTRICT
);

ALTER TABLE rescue_request
    ADD CONSTRAINT fk_rescue_additional_request
    FOREIGN KEY (additional_rescue_request_id)
    REFERENCES additional_rescue_request(additional_rescue_request_id)
    ON DELETE SET NULL;

CREATE TABLE sos_completion_confirmation (
    confirmation_id uuid PRIMARY KEY DEFAULT uuidv7(),
    sos_request_id uuid NOT NULL REFERENCES sos_request(sos_request_id) ON DELETE CASCADE,
    initiated_by_rescue_request_id uuid NOT NULL REFERENCES rescue_request(rescue_request_id) ON DELETE RESTRICT,
    attempt_number integer NOT NULL CHECK (attempt_number > 0),
    status varchar(30) NOT NULL DEFAULT 'pending'
        CHECK (status IN ('pending', 'customer_confirmed', 'continued', 'auto_closed')),
    started_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    expires_at timestamptz NOT NULL,
    responded_at timestamptz,
    continue_reason varchar(100),
    continue_description varchar(1000),
    continue_evidence_url varchar(2048),
    CONSTRAINT ck_sos_completion_expiry CHECK (expires_at > started_at),
    CONSTRAINT ck_sos_completion_response CHECK (
        (status = 'pending' AND responded_at IS NULL)
        OR (status <> 'pending' AND responded_at IS NOT NULL)
    ),
    CONSTRAINT ck_sos_completion_continue_reason CHECK (
        status <> 'continued' OR NULLIF(btrim(continue_reason), '') IS NOT NULL
    )
);

-- 4. Evidence
CREATE TABLE evidence_password (
    user_id uuid PRIMARY KEY,
    password_hash varchar(60) NOT NULL,
    is_enabled boolean NOT NULL DEFAULT false,
    failed_attempt_count integer NOT NULL DEFAULT 0 CHECK (failed_attempt_count >= 0),
    locked_until timestamptz,
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp()
);

CREATE TABLE evidence (
    evidence_id uuid PRIMARY KEY DEFAULT uuidv7(),
    owner_user_id uuid NOT NULL,
    sos_request_id uuid,
    evidence_group_id uuid NOT NULL,
    version_number integer NOT NULL DEFAULT 1 CHECK (version_number > 0),
    version_status varchar(20) NOT NULL DEFAULT 'ACTIVE' CHECK (version_status IN ('ACTIVE', 'HIDDEN')),
    evidence_title varchar(150) NOT NULL,
    description text,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    deleted_at timestamptz,
    hidden_at timestamptz,
    CONSTRAINT uq_evidence_group_version UNIQUE (evidence_group_id, version_number)
);

CREATE TABLE evidence_file_deletion (
    owner_user_id uuid NOT NULL,
    file_name varchar(128) NOT NULL,
    queued_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    PRIMARY KEY (owner_user_id, file_name)
);

CREATE TABLE evidence_attachment (
    evidence_attachment_id uuid PRIMARY KEY DEFAULT uuidv7(),
    evidence_id uuid NOT NULL,
    media_type varchar(20) NOT NULL CHECK (media_type IN ('image', 'video', 'audio')),
    file_url varchar(2048) NOT NULL,
    file_size_bytes bigint NOT NULL CHECK (file_size_bytes > 0 AND file_size_bytes <= 20971520),
    captured_at timestamptz,
    sort_order integer NOT NULL CHECK (sort_order BETWEEN 1 AND 5),
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT fk_evidence_attachment_evidence
        FOREIGN KEY (evidence_id) REFERENCES evidence(evidence_id) ON DELETE CASCADE,
    CONSTRAINT uq_evidence_attachment_sort_order UNIQUE (evidence_id, sort_order)
);

CREATE TABLE evidence_access_request (
    evidence_access_request_id uuid PRIMARY KEY DEFAULT uuidv7(),
    requested_by_staff_id uuid NOT NULL REFERENCES staff(staff_id) ON DELETE RESTRICT,
    target_user_id uuid NOT NULL REFERENCES app_user(app_user_id) ON DELETE RESTRICT,
    target_sos_request_id uuid REFERENCES sos_request(sos_request_id) ON DELETE RESTRICT,
    reason varchar(1000) NOT NULL CHECK (char_length(btrim(reason)) BETWEEN 1 AND 1000),
    scope_type varchar(20) NOT NULL CHECK (scope_type IN ('items', 'sos')),
    requested_permissions text[] NOT NULL CHECK (cardinality(requested_permissions) BETWEEN 1 AND 2
        AND requested_permissions <@ ARRAY['view','export']::text[]),
    status varchar(20) NOT NULL DEFAULT 'pending' CHECK (status IN ('pending', 'approved', 'rejected', 'expired')),
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    request_expires_at timestamptz NOT NULL,
    approved_at timestamptz,
    rejected_at timestamptz,
    CHECK (request_expires_at > created_at),
    CHECK ((status = 'approved' AND approved_at IS NOT NULL AND rejected_at IS NULL)
        OR (status = 'rejected' AND rejected_at IS NOT NULL AND approved_at IS NULL)
        OR (status IN ('pending', 'expired') AND approved_at IS NULL AND rejected_at IS NULL))
);

CREATE TABLE evidence_access_request_item (
    evidence_access_request_item_id uuid PRIMARY KEY DEFAULT uuidv7(),
    evidence_access_request_id uuid NOT NULL REFERENCES evidence_access_request(evidence_access_request_id) ON DELETE CASCADE,
    evidence_id uuid NOT NULL REFERENCES evidence(evidence_id) ON DELETE RESTRICT,
    UNIQUE (evidence_access_request_id, evidence_id)
);

CREATE TABLE evidence_access_grant (
    evidence_access_grant_id uuid PRIMARY KEY DEFAULT uuidv7(),
    evidence_access_request_id uuid NOT NULL UNIQUE REFERENCES evidence_access_request(evidence_access_request_id) ON DELETE CASCADE,
    granted_to_staff_id uuid NOT NULL REFERENCES staff(staff_id) ON DELETE RESTRICT,
    target_user_id uuid NOT NULL REFERENCES app_user(app_user_id) ON DELETE RESTRICT,
    permissions text[] NOT NULL CHECK (cardinality(permissions) BETWEEN 1 AND 2
        AND permissions <@ ARRAY['view','export']::text[]),
    granted_at timestamptz NOT NULL,
    expires_at timestamptz NOT NULL,
    revoked_at timestamptz,
    status varchar(20) NOT NULL DEFAULT 'active' CHECK (status IN ('active', 'revoked', 'expired')),
    CHECK (expires_at > granted_at),
    CHECK ((status = 'revoked' AND revoked_at IS NOT NULL)
        OR (status IN ('active', 'expired') AND revoked_at IS NULL))
);

CREATE TABLE evidence_access_audit_log (
    evidence_access_audit_log_id uuid PRIMARY KEY DEFAULT uuidv7(),
    evidence_access_request_id uuid NOT NULL REFERENCES evidence_access_request(evidence_access_request_id) ON DELETE RESTRICT,
    evidence_access_grant_id uuid REFERENCES evidence_access_grant(evidence_access_grant_id) ON DELETE RESTRICT,
    actor_app_user_id uuid REFERENCES app_user(app_user_id) ON DELETE RESTRICT,
    actor_staff_id uuid REFERENCES staff(staff_id) ON DELETE RESTRICT,
    evidence_id uuid REFERENCES evidence(evidence_id) ON DELETE RESTRICT,
    action varchar(50) NOT NULL,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    metadata jsonb NOT NULL DEFAULT '{}'::jsonb,
    CHECK (num_nonnulls(actor_app_user_id, actor_staff_id) <= 1)
);

CREATE INDEX ix_evidence_access_request_user_status
    ON evidence_access_request (target_user_id, status, created_at DESC);
CREATE INDEX ix_evidence_access_request_admin
    ON evidence_access_request (requested_by_staff_id, created_at DESC);
CREATE INDEX ix_evidence_access_grant_admin_expiry
    ON evidence_access_grant (granted_to_staff_id, expires_at DESC);
CREATE INDEX ix_evidence_access_audit_request
    ON evidence_access_audit_log (evidence_access_request_id, created_at);
CREATE INDEX ix_auth_token_evidence_access_context
    ON auth_token (app_user_id, context_id, created_at DESC)
    WHERE purpose = 'evidence_access_approval';

-- 5. Map and reports
CREATE TABLE checkpoint (
    checkpoint_id uuid PRIMARY KEY DEFAULT uuidv7(),
    checkpoint_name varchar(150) NOT NULL,
    description text,
    location geometry(Point, 4326) NOT NULL,
    risk_level varchar(30) NOT NULL CHECK (risk_level IN ('unknown', 'low', 'medium', 'high', 'critical')),
    status varchar(30) NOT NULL DEFAULT 'pending' CHECK (status IN ('pending', 'approved', 'rejected', 'archived')),
    visibility varchar(20) NOT NULL DEFAULT 'public',
    expires_at timestamptz,
    client_request_id uuid,
    image_file_name varchar(255),
    image_owner_id uuid,
    created_by_app_user_id uuid,
    created_by_staff_id uuid,
    reviewed_by_staff_id uuid,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT ck_checkpoint_visibility CHECK (visibility IN ('public', 'private')),
    CONSTRAINT ck_checkpoint_creator CHECK (created_by_app_user_id IS NOT NULL OR created_by_staff_id IS NOT NULL)
);

CREATE TABLE dangerous_route (
    route_id uuid PRIMARY KEY DEFAULT uuidv7(),
    route_name varchar(150) NOT NULL,
    description text,
    path_geometry geometry(LineString, 4326) NOT NULL,
    risk_level varchar(30) NOT NULL CHECK (risk_level IN ('unknown', 'low', 'medium', 'high', 'critical')),
    status varchar(30) NOT NULL DEFAULT 'pending' CHECK (status IN ('pending', 'approved', 'rejected', 'archived')),
    visibility varchar(20) NOT NULL DEFAULT 'public',
    expires_at timestamptz,
    image_file_name varchar(255),
    image_owner_id uuid,
    created_by_app_user_id uuid,
    created_by_staff_id uuid,
    reviewed_by_staff_id uuid,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT ck_route_visibility CHECK (visibility IN ('public', 'private')),
    CONSTRAINT ck_route_creator CHECK (created_by_app_user_id IS NOT NULL OR created_by_staff_id IS NOT NULL)
);

CREATE TABLE danger_zone (
    zone_id uuid PRIMARY KEY DEFAULT uuidv7(),
    zone_name varchar(150) NOT NULL,
    description text,
    created_type varchar(30) NOT NULL CHECK (created_type IN ('MANUAL', 'AUTOMATIC')),
    created_by_staff_id uuid,
    boundary_geometry geometry(Polygon, 4326) NOT NULL,
    risk_level varchar(30) NOT NULL CHECK (risk_level IN ('unknown', 'low', 'medium', 'high', 'critical')),
    status varchar(30) NOT NULL DEFAULT 'pending' CHECK (status IN ('pending', 'approved', 'rejected', 'archived')),
    expires_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT ck_zone_creator CHECK ((created_type = 'MANUAL' AND created_by_staff_id IS NOT NULL) OR (created_type = 'AUTOMATIC' AND created_by_staff_id IS NULL))
);

CREATE TABLE danger_zone_checkpoint (
    danger_zone_checkpoint_id uuid PRIMARY KEY DEFAULT uuidv7(),
    danger_zone_id uuid NOT NULL,
    checkpoint_id uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    UNIQUE (danger_zone_id, checkpoint_id)
);

CREATE TABLE comment (
    comment_id uuid PRIMARY KEY DEFAULT uuidv7(),
    author_user_id uuid NOT NULL,
    checkpoint_id uuid,
    route_id uuid,
    zone_id uuid,
    parent_comment_id uuid,
    content text NOT NULL,
    status varchar(30) NOT NULL DEFAULT 'published' CHECK (status IN ('pending', 'published', 'hidden', 'deleted')),
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT ck_comment_target CHECK (num_nonnulls(checkpoint_id, route_id, zone_id) = 1)
);

CREATE TABLE report (
    report_id uuid PRIMARY KEY DEFAULT uuidv7(),
    reporter_user_id uuid NOT NULL,
    checkpoint_id uuid,
    route_id uuid,
    zone_id uuid,
    comment_id uuid,
    reported_app_user_id uuid,
    reported_staff_id uuid,
    sos_request_id uuid,
    reason text NOT NULL,
    status varchar(30) NOT NULL DEFAULT 'pending' CHECK (status IN ('pending', 'reviewing', 'valid', 'invalid')),
    reviewed_by_staff_id uuid,
    review_note text,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    reviewed_at timestamptz,
    image_url text,
    CONSTRAINT ck_report_target CHECK (
        num_nonnulls(
            checkpoint_id, route_id, zone_id, comment_id,
            reported_app_user_id, reported_staff_id, sos_request_id
        ) = 1
    )
);

COMMENT ON COLUMN report.sos_request_id IS
    'SOS target of this report; exactly one report target must be populated.';
COMMENT ON COLUMN report.image_url IS
    'Optional Cloudinary report image; null when no image is attached.';

-- 6. Notifications
CREATE TABLE notification (
    notification_id uuid PRIMARY KEY DEFAULT uuidv7(),
    created_by_app_user_id uuid,
    created_by_staff_id uuid,
    notification_type varchar(30) NOT NULL,
    title varchar(150) NOT NULL,
    content text NOT NULL,
    target_type varchar(30),
    target_id uuid,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    expires_at timestamptz,
    lifecycle_status varchar(20) NOT NULL DEFAULT 'sent',
    target_audiences text[] NOT NULL DEFAULT ARRAY[]::text[],
    recipient_scope varchar(20) NOT NULL DEFAULT 'all',
    province_code varchar(2),
    commune_code varchar(5),
    scheduled_at timestamptz,
    processing_started_at timestamptz,
    sent_at timestamptz,
    failed_at timestamptz,
    failure_reason varchar(1000),
    delivery_attempts integer NOT NULL DEFAULT 0,
    is_hidden_by_creator boolean NOT NULL DEFAULT false,
    CONSTRAINT ck_notification_lifecycle_status CHECK (
        lifecycle_status IN ('scheduled', 'processing', 'sent', 'failed')
    ),
    CONSTRAINT ck_notification_recipient_scope CHECK (recipient_scope IN ('all', 'by_location')),
    CONSTRAINT ck_notification_location_scope CHECK (
        (recipient_scope = 'all' AND province_code IS NULL AND commune_code IS NULL)
        OR (recipient_scope = 'by_location' AND province_code ~ '^[0-9]{2}$'
            AND (commune_code IS NULL OR commune_code ~ '^[0-9]{5}$'))
    ),
    CONSTRAINT ck_notification_schedule CHECK (
        lifecycle_status <> 'scheduled' OR scheduled_at IS NOT NULL
    ),
    CONSTRAINT ck_notification_attempts CHECK (delivery_attempts >= 0)
);

CREATE TABLE notification_recipient (
    recipient_id uuid PRIMARY KEY DEFAULT uuidv7(),
    notification_id uuid NOT NULL,
    app_user_id uuid,
    staff_id uuid,
    delivery_status varchar(30) NOT NULL DEFAULT 'pending',
    delivered_at timestamptz,
    read_at timestamptz,
    is_hidden boolean NOT NULL DEFAULT false,
    last_error varchar(1000),
    CONSTRAINT notification_recipient_delivery_status_check CHECK (
        delivery_status IN ('pending', 'delivered', 'dispatched', 'failed')
    ),
    CONSTRAINT ck_notification_recipient_owner CHECK ((app_user_id IS NOT NULL) <> (staff_id IS NOT NULL)),
    UNIQUE (notification_id, app_user_id),
    UNIQUE (notification_id, staff_id)
);

-- 7. Credibility, violations and supporter points
CREATE TABLE credibility_rule (
    rule_id uuid PRIMARY KEY DEFAULT uuidv7(),
    rule_name varchar(150) NOT NULL,
    event_type varchar(30) NOT NULL,
    point_delta integer NOT NULL,
    daily_point_limit integer CHECK (daily_point_limit IS NULL OR daily_point_limit >= 0),
    max_occurrences_per_day integer CHECK (max_occurrences_per_day IS NULL OR max_occurrences_per_day >= 0),
    threshold_value numeric(12,2),
    is_active boolean NOT NULL DEFAULT true,
    created_by_staff_id uuid NOT NULL,
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp()
);

CREATE TABLE credibility_restriction_rule (
    restriction_rule_id uuid PRIMARY KEY DEFAULT uuidv7(),
    restriction_name varchar(150) NOT NULL,
    min_score integer NOT NULL,
    max_score integer NOT NULL,
    action_code varchar(100) NOT NULL,
    access_type varchar(20) NOT NULL DEFAULT 'ALLOW',
    max_usage integer,
    window_minutes integer,
    description text NOT NULL,
    is_active boolean NOT NULL DEFAULT true,
    effective_from timestamptz NOT NULL DEFAULT clock_timestamp(),
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    updated_by_staff_id uuid NOT NULL,
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    version integer NOT NULL DEFAULT 1,
    CHECK (min_score <= max_score),
    CHECK (access_type IN ('ALLOW', 'LIMIT', 'REVIEW', 'LIMIT_REVIEW', 'BLOCK')),
    CHECK (max_usage IS NULL OR max_usage > 0),
    CHECK (window_minutes IS NULL OR window_minutes > 0),
    CHECK (
        (access_type IN ('LIMIT', 'LIMIT_REVIEW')
            AND max_usage IS NOT NULL AND window_minutes IS NOT NULL)
        OR (access_type NOT IN ('LIMIT', 'LIMIT_REVIEW')
            AND max_usage IS NULL AND window_minutes IS NULL)
    )
);

CREATE TABLE credibility_restriction_rule_history (
    history_id uuid PRIMARY KEY DEFAULT uuidv7(),
    restriction_rule_id uuid NOT NULL,
    updated_by_staff_id uuid NOT NULL,
    previous_version integer NOT NULL,
    new_version integer NOT NULL,
    old_values jsonb NOT NULL,
    new_values jsonb NOT NULL,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    notification_id uuid NOT NULL,
    CONSTRAINT fk_restriction_history_notification
        FOREIGN KEY (notification_id) REFERENCES notification(notification_id) ON DELETE RESTRICT,
    CONSTRAINT fk_restriction_history_rule
        FOREIGN KEY (restriction_rule_id) REFERENCES credibility_restriction_rule(restriction_rule_id) ON DELETE RESTRICT,
    CONSTRAINT fk_restriction_history_staff
        FOREIGN KEY (updated_by_staff_id) REFERENCES staff(staff_id) ON DELETE RESTRICT,
    CONSTRAINT ck_restriction_history_version CHECK (
        previous_version >= 1 AND new_version = previous_version + 1
    )
);

CREATE TABLE feature_usage_event (
    usage_event_id uuid PRIMARY KEY DEFAULT uuidv7(),
    user_id uuid NOT NULL,
    feature_code varchar(100) NOT NULL,
    request_id varchar(200) NOT NULL,
    status varchar(20) NOT NULL DEFAULT 'reserved',
    occurred_at timestamptz,
    reservation_expires_at timestamptz NOT NULL,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT fk_feature_usage_user
        FOREIGN KEY (user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE,
    CONSTRAINT ck_feature_usage_status CHECK (status IN ('reserved', 'completed')),
    CONSTRAINT ck_feature_usage_expiry CHECK (reservation_expires_at >= created_at)
);

CREATE TABLE violation_behavior (
    behavior_id uuid PRIMARY KEY DEFAULT uuidv7(),
    behavior_code varchar(100) NOT NULL UNIQUE,
    behavior_name varchar(150) NOT NULL,
    description text NOT NULL,
    severity varchar(20) NOT NULL CHECK (severity IN ('low', 'medium', 'high', 'critical')),
    is_active boolean NOT NULL DEFAULT true,
    target_actor_type varchar(20) NOT NULL DEFAULT 'GENERAL',
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT ck_violation_behavior_actor CHECK (
        target_actor_type IN ('GENERAL', 'CUSTOMER', 'SUPPORTER')
    )
);

CREATE TABLE penalty (
    penalty_id uuid PRIMARY KEY DEFAULT uuidv7(),
    behavior_id uuid NOT NULL,
    penalty_name varchar(150) NOT NULL,
    credibility_deduction integer NOT NULL,
    support_point_deduction integer NOT NULL DEFAULT 0 CHECK (support_point_deduction BETWEEN 0 AND 100),
    suspension_minutes integer NOT NULL CHECK (suspension_minutes >= 0),
    is_permanent_suspension boolean NOT NULL DEFAULT false,
    is_active boolean NOT NULL DEFAULT true,
    created_by_staff_id uuid NOT NULL,
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT uq_penalty_id_behavior UNIQUE (penalty_id, behavior_id),
    CONSTRAINT ck_penalty_credibility_deduction CHECK (credibility_deduction BETWEEN 0 AND 100),
    CONSTRAINT ck_penalty_permanent_suspension CHECK (
        NOT is_permanent_suspension OR suspension_minutes = 0
    )
);

CREATE TABLE violation_record (
    violation_record_id uuid PRIMARY KEY DEFAULT uuidv7(),
    user_id uuid NOT NULL,
    behavior_id uuid NOT NULL,
    penalty_id uuid NOT NULL,
    source_report_id uuid,
    handled_by_staff_id uuid,
    status varchar(30) NOT NULL DEFAULT 'valid' CHECK (status IN ('pending', 'valid', 'revoked')),
    applied_credibility_deduction integer NOT NULL CHECK (applied_credibility_deduction >= 0),
    applied_support_point_deduction integer NOT NULL DEFAULT 0 CHECK (applied_support_point_deduction >= 0),
    applied_suspension_minutes integer NOT NULL CHECK (applied_suspension_minutes >= 0),
    applied_permanent_suspension boolean NOT NULL DEFAULT false,
    reason text NOT NULL,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    resolved_at timestamptz
);

CREATE TABLE credibility_history (
    history_id uuid PRIMARY KEY DEFAULT uuidv7(),
    user_id uuid NOT NULL,
    rule_id uuid,
    violation_record_id uuid,
    point_delta integer NOT NULL,
    balance_after integer NOT NULL,
    reason text NOT NULL,
    idempotency_key text NOT NULL UNIQUE,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp()
);

CREATE TABLE credibility_check_in (
    check_in_id uuid PRIMARY KEY DEFAULT uuidv7(),
    user_id uuid NOT NULL REFERENCES app_user(app_user_id) ON DELETE CASCADE,
    check_in_date date NOT NULL,
    streak_days integer NOT NULL CHECK (streak_days > 0),
    reward_points integer NOT NULL DEFAULT 0,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT ck_credibility_check_in_reward_points CHECK (reward_points BETWEEN 0 AND 10),
    CONSTRAINT ux_credibility_check_in_user_date UNIQUE (user_id, check_in_date)
);

CREATE TABLE supporter_performance (
    supporter_user_id uuid PRIMARY KEY,
    completed_rescues integer NOT NULL DEFAULT 0 CHECK (completed_rescues >= 0),
    cancelled_rescues integer NOT NULL DEFAULT 0 CHECK (cancelled_rescues >= 0),
    average_response_seconds numeric(12,2) CHECK (average_response_seconds IS NULL OR average_response_seconds >= 0),
    current_support_points integer NOT NULL DEFAULT 0 CHECK (current_support_points BETWEEN 0 AND 100),
    lifecycle_data jsonb NOT NULL DEFAULT '{"version":1,"events":[],"summary":{}}'::jsonb,
    updated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT ck_supporter_lifecycle_shape CHECK (
        jsonb_typeof(lifecycle_data) = 'object'
        AND jsonb_typeof(lifecycle_data -> 'events') = 'array'
        AND jsonb_typeof(lifecycle_data -> 'summary') = 'object'
    )
);

CREATE TABLE support_point_history (
    support_point_history_id uuid PRIMARY KEY DEFAULT uuidv7(),
    supporter_user_id uuid NOT NULL,
    rescue_request_id uuid,
    violation_record_id uuid,
    source_restore_request_id uuid,
    point_delta integer NOT NULL,
    balance_after integer NOT NULL,
    event_type varchar(30) NOT NULL,
    reason text NOT NULL,
    performed_by_staff_id uuid,
    idempotency_key varchar(200) NOT NULL UNIQUE,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT ck_support_history_event_type CHECK (event_type IN (
        'account_initialization', 'manual_adjustment', 'rescue_reward',
        'violation_penalty', 'restoration', 'reinstatement_adjustment'
    )),
    CONSTRAINT ck_support_history_source CHECK (
        (event_type = 'account_initialization'
            AND point_delta > 0
            AND performed_by_staff_id IS NULL
            AND rescue_request_id IS NULL
            AND violation_record_id IS NULL
            AND source_restore_request_id IS NULL)
        OR (event_type = 'manual_adjustment'
            AND point_delta <> 0
            AND performed_by_staff_id IS NOT NULL
            AND rescue_request_id IS NULL
            AND violation_record_id IS NULL
            AND source_restore_request_id IS NULL)
        OR (event_type = 'rescue_reward'
            AND point_delta > 0
            AND rescue_request_id IS NOT NULL
            AND violation_record_id IS NULL
            AND source_restore_request_id IS NULL)
        OR (event_type = 'violation_penalty'
            AND point_delta < 0
            AND performed_by_staff_id IS NOT NULL
            AND rescue_request_id IS NULL
            AND violation_record_id IS NOT NULL
            AND source_restore_request_id IS NULL)
        OR (event_type = 'restoration'
            AND point_delta > 0
            AND performed_by_staff_id IS NOT NULL
            AND rescue_request_id IS NULL
            AND violation_record_id IS NULL
            AND source_restore_request_id IS NOT NULL)
        OR (event_type = 'reinstatement_adjustment'
            AND point_delta <> 0
            AND performed_by_staff_id IS NOT NULL
            AND rescue_request_id IS NULL
            AND violation_record_id IS NULL
            AND source_restore_request_id IS NULL)
    )
);

CREATE TABLE point_restore_request (
    restore_request_id uuid PRIMARY KEY DEFAULT uuidv7(),
    requester_user_id uuid NOT NULL,
    credibility_history_id uuid,
    support_point_history_id uuid,
    request_content text NOT NULL,
    status varchar(30) NOT NULL DEFAULT 'pending' CHECK (status IN ('pending', 'approved', 'rejected')),
    restored_points integer CHECK (restored_points IS NULL OR restored_points >= 0),
    review_note text,
    reviewed_by_staff_id uuid,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    reviewed_at timestamptz,
    CONSTRAINT ck_restore_source CHECK (num_nonnulls(credibility_history_id, support_point_history_id) = 1),
    CONSTRAINT ck_restore_decision CHECK ((status = 'pending' AND reviewed_by_staff_id IS NULL AND reviewed_at IS NULL) OR (status <> 'pending'))
);

-- 8. AI and audit logs
CREATE TABLE ai_chat_log (
    ai_chat_log_id uuid PRIMARY KEY DEFAULT uuidv7(),
    user_id uuid NOT NULL,
    session_key uuid NOT NULL,
    user_message text NOT NULL,
    ai_response text,
    model_name varchar(150) NOT NULL,
    status varchar(30) NOT NULL DEFAULT 'pending' CHECK (status IN ('pending', 'completed', 'failed')),
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    completed_at timestamptz
);

CREATE TABLE ai_analysis_result (
    analysis_id uuid PRIMARY KEY DEFAULT uuidv7(),
    target_app_user_id uuid,
    target_staff_id uuid,
    checkpoint_id uuid,
    route_id uuid,
    zone_id uuid,
    comment_id uuid,
    report_id uuid REFERENCES report(report_id) ON DELETE CASCADE,
    analysis_type varchar(30) NOT NULL,
    result_payload jsonb NOT NULL,
    confidence_score numeric(5,4) CHECK (confidence_score IS NULL OR confidence_score BETWEEN 0 AND 1),
    model_version varchar(100) NOT NULL,
    review_status varchar(30) NOT NULL DEFAULT 'unreviewed' CHECK (review_status IN ('unreviewed', 'accepted', 'rejected')),
    reviewed_by_staff_id uuid,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT ai_analysis_result_analysis_type_check CHECK (
        analysis_type IN ('spam_detection', 'danger_assessment', 'content_moderation', 'report_moderation')
    )
);

CREATE TABLE system_activity_log (
    activity_log_id uuid PRIMARY KEY DEFAULT uuidv7(),
    actor_app_user_id uuid,
    actor_staff_id uuid,
    action_code varchar(100) NOT NULL,
    entity_type varchar(30),
    entity_id uuid,
    result varchar(20) NOT NULL CHECK (result IN ('success', 'failure', 'denied')),
    request_id uuid,
    ip_address inet,
    metadata jsonb,
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT ck_activity_actor CHECK (num_nonnulls(actor_app_user_id, actor_staff_id) <= 1)
);

-- Foreign keys. Added after all tables so circular audit/history references are valid.
ALTER TABLE staff ADD CONSTRAINT fk_staff_created_by FOREIGN KEY (created_by_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;
ALTER TABLE auth_token ADD CONSTRAINT fk_auth_token_user FOREIGN KEY (app_user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE auth_token ADD CONSTRAINT fk_auth_token_staff FOREIGN KEY (staff_id) REFERENCES staff(staff_id) ON DELETE CASCADE;
ALTER TABLE login_device ADD CONSTRAINT fk_login_device_user FOREIGN KEY (app_user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE login_device ADD CONSTRAINT fk_login_device_staff FOREIGN KEY (staff_id) REFERENCES staff(staff_id) ON DELETE CASCADE;
ALTER TABLE ekyc_verification ADD CONSTRAINT fk_ekyc_user FOREIGN KEY (app_user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE ekyc_verification ADD CONSTRAINT fk_ekyc_reviewer FOREIGN KEY (reviewed_by_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;
ALTER TABLE safety_circle ADD CONSTRAINT fk_circle_owner FOREIGN KEY (owner_user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE safety_circle_member ADD CONSTRAINT fk_circle_member_circle FOREIGN KEY (circle_id) REFERENCES safety_circle(circle_id) ON DELETE CASCADE;
ALTER TABLE safety_circle_member ADD CONSTRAINT fk_circle_member_user FOREIGN KEY (member_user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE contact ADD CONSTRAINT fk_contact_owner FOREIGN KEY (owner_user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE contact ADD CONSTRAINT fk_contact_linked_user FOREIGN KEY (linked_user_id) REFERENCES app_user(app_user_id) ON DELETE SET NULL;
ALTER TABLE sos_shortcut ADD CONSTRAINT fk_shortcut_user FOREIGN KEY (user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE sos_extension_device ADD CONSTRAINT fk_extension_owner FOREIGN KEY (owner_user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE sos_request ADD CONSTRAINT fk_sos_requester FOREIGN KEY (requester_user_id) REFERENCES app_user(app_user_id) ON DELETE RESTRICT;
ALTER TABLE sos_request ADD CONSTRAINT fk_sos_shortcut FOREIGN KEY (shortcut_id) REFERENCES sos_shortcut(shortcut_id) ON DELETE SET NULL;
ALTER TABLE sos_request ADD CONSTRAINT fk_sos_extension FOREIGN KEY (extension_device_id) REFERENCES sos_extension_device(extension_device_id) ON DELETE SET NULL;
ALTER TABLE rescue_request ADD CONSTRAINT fk_rescue_sos FOREIGN KEY (sos_request_id) REFERENCES sos_request(sos_request_id) ON DELETE CASCADE;
ALTER TABLE rescue_request ADD CONSTRAINT fk_rescue_supporter FOREIGN KEY (supporter_user_id) REFERENCES app_user(app_user_id) ON DELETE RESTRICT;
ALTER TABLE rescue_request ADD CONSTRAINT fk_rescue_dispatcher FOREIGN KEY (dispatcher_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;
ALTER TABLE evidence_password ADD CONSTRAINT fk_evidence_password_user FOREIGN KEY (user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE evidence ADD CONSTRAINT fk_evidence_owner FOREIGN KEY (owner_user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE evidence ADD CONSTRAINT fk_evidence_sos FOREIGN KEY (sos_request_id) REFERENCES sos_request(sos_request_id) ON DELETE SET NULL;
ALTER TABLE checkpoint ADD CONSTRAINT fk_checkpoint_user_creator FOREIGN KEY (created_by_app_user_id) REFERENCES app_user(app_user_id) ON DELETE SET NULL;
ALTER TABLE checkpoint ADD CONSTRAINT fk_checkpoint_staff_creator FOREIGN KEY (created_by_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;
ALTER TABLE checkpoint ADD CONSTRAINT fk_checkpoint_reviewer FOREIGN KEY (reviewed_by_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;
ALTER TABLE dangerous_route ADD CONSTRAINT fk_route_user_creator FOREIGN KEY (created_by_app_user_id) REFERENCES app_user(app_user_id) ON DELETE SET NULL;
ALTER TABLE dangerous_route ADD CONSTRAINT fk_route_staff_creator FOREIGN KEY (created_by_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;
ALTER TABLE dangerous_route ADD CONSTRAINT fk_route_reviewer FOREIGN KEY (reviewed_by_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;
ALTER TABLE danger_zone ADD CONSTRAINT fk_zone_creator FOREIGN KEY (created_by_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;
ALTER TABLE danger_zone_checkpoint ADD CONSTRAINT fk_zone_checkpoint_zone FOREIGN KEY (danger_zone_id) REFERENCES danger_zone(zone_id) ON DELETE CASCADE;
ALTER TABLE danger_zone_checkpoint ADD CONSTRAINT fk_zone_checkpoint_checkpoint FOREIGN KEY (checkpoint_id) REFERENCES checkpoint(checkpoint_id) ON DELETE CASCADE;
ALTER TABLE comment ADD CONSTRAINT fk_comment_author FOREIGN KEY (author_user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE comment ADD CONSTRAINT fk_comment_checkpoint FOREIGN KEY (checkpoint_id) REFERENCES checkpoint(checkpoint_id) ON DELETE CASCADE;
ALTER TABLE comment ADD CONSTRAINT fk_comment_route FOREIGN KEY (route_id) REFERENCES dangerous_route(route_id) ON DELETE CASCADE;
ALTER TABLE comment ADD CONSTRAINT fk_comment_zone FOREIGN KEY (zone_id) REFERENCES danger_zone(zone_id) ON DELETE CASCADE;
ALTER TABLE comment ADD CONSTRAINT fk_comment_parent FOREIGN KEY (parent_comment_id) REFERENCES comment(comment_id) ON DELETE CASCADE;
ALTER TABLE report ADD CONSTRAINT fk_reporter FOREIGN KEY (reporter_user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE report ADD CONSTRAINT fk_report_checkpoint FOREIGN KEY (checkpoint_id) REFERENCES checkpoint(checkpoint_id) ON DELETE CASCADE;
ALTER TABLE report ADD CONSTRAINT fk_report_route FOREIGN KEY (route_id) REFERENCES dangerous_route(route_id) ON DELETE CASCADE;
ALTER TABLE report ADD CONSTRAINT fk_report_zone FOREIGN KEY (zone_id) REFERENCES danger_zone(zone_id) ON DELETE CASCADE;
ALTER TABLE report ADD CONSTRAINT fk_report_comment FOREIGN KEY (comment_id) REFERENCES comment(comment_id) ON DELETE CASCADE;
ALTER TABLE report ADD CONSTRAINT fk_reported_user FOREIGN KEY (reported_app_user_id) REFERENCES app_user(app_user_id) ON DELETE SET NULL;
ALTER TABLE report ADD CONSTRAINT fk_reported_staff FOREIGN KEY (reported_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;
ALTER TABLE report ADD CONSTRAINT fk_report_reviewer FOREIGN KEY (reviewed_by_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;
ALTER TABLE report ADD CONSTRAINT fk_report_sos FOREIGN KEY (sos_request_id) REFERENCES sos_request(sos_request_id) ON DELETE CASCADE;
ALTER TABLE notification ADD CONSTRAINT fk_notification_app_creator FOREIGN KEY (created_by_app_user_id) REFERENCES app_user(app_user_id) ON DELETE SET NULL;
ALTER TABLE notification ADD CONSTRAINT fk_notification_staff_creator FOREIGN KEY (created_by_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;
ALTER TABLE notification_recipient ADD CONSTRAINT fk_recipient_notification FOREIGN KEY (notification_id) REFERENCES notification(notification_id) ON DELETE CASCADE;
ALTER TABLE notification_recipient ADD CONSTRAINT fk_recipient_app_user FOREIGN KEY (app_user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE notification_recipient ADD CONSTRAINT fk_recipient_staff FOREIGN KEY (staff_id) REFERENCES staff(staff_id) ON DELETE CASCADE;
ALTER TABLE supporter_presence ADD CONSTRAINT fk_supporter_presence_user FOREIGN KEY (supporter_user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE credibility_rule ADD CONSTRAINT fk_cred_rule_creator FOREIGN KEY (created_by_staff_id) REFERENCES staff(staff_id) ON DELETE RESTRICT;
ALTER TABLE credibility_restriction_rule ADD CONSTRAINT fk_restriction_updater FOREIGN KEY (updated_by_staff_id) REFERENCES staff(staff_id) ON DELETE RESTRICT;
ALTER TABLE penalty ADD CONSTRAINT fk_penalty_behavior FOREIGN KEY (behavior_id) REFERENCES violation_behavior(behavior_id) ON DELETE RESTRICT;
ALTER TABLE penalty ADD CONSTRAINT fk_penalty_creator FOREIGN KEY (created_by_staff_id) REFERENCES staff(staff_id) ON DELETE RESTRICT;
ALTER TABLE violation_record ADD CONSTRAINT fk_violation_user FOREIGN KEY (user_id) REFERENCES app_user(app_user_id) ON DELETE RESTRICT;
ALTER TABLE violation_record ADD CONSTRAINT fk_violation_behavior FOREIGN KEY (behavior_id) REFERENCES violation_behavior(behavior_id) ON DELETE RESTRICT;
ALTER TABLE violation_record ADD CONSTRAINT fk_violation_penalty_behavior FOREIGN KEY (penalty_id, behavior_id) REFERENCES penalty(penalty_id, behavior_id) ON DELETE RESTRICT;
ALTER TABLE violation_record ADD CONSTRAINT fk_violation_report FOREIGN KEY (source_report_id) REFERENCES report(report_id) ON DELETE SET NULL;
ALTER TABLE violation_record ADD CONSTRAINT fk_violation_handler FOREIGN KEY (handled_by_staff_id) REFERENCES staff(staff_id) ON DELETE RESTRICT;
ALTER TABLE credibility_history ADD CONSTRAINT fk_cred_history_user FOREIGN KEY (user_id) REFERENCES app_user(app_user_id) ON DELETE RESTRICT;
ALTER TABLE credibility_history ADD CONSTRAINT fk_cred_history_rule FOREIGN KEY (rule_id) REFERENCES credibility_rule(rule_id) ON DELETE SET NULL;
ALTER TABLE credibility_history ADD CONSTRAINT fk_cred_history_violation FOREIGN KEY (violation_record_id) REFERENCES violation_record(violation_record_id) ON DELETE SET NULL;
ALTER TABLE supporter_performance ADD CONSTRAINT fk_performance_supporter FOREIGN KEY (supporter_user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE support_point_history ADD CONSTRAINT fk_support_history_supporter FOREIGN KEY (supporter_user_id) REFERENCES app_user(app_user_id) ON DELETE RESTRICT;
ALTER TABLE support_point_history ADD CONSTRAINT fk_support_history_rescue FOREIGN KEY (rescue_request_id) REFERENCES rescue_request(rescue_request_id) ON DELETE RESTRICT;
ALTER TABLE support_point_history ADD CONSTRAINT fk_support_history_violation FOREIGN KEY (violation_record_id) REFERENCES violation_record(violation_record_id) ON DELETE RESTRICT;
ALTER TABLE support_point_history ADD CONSTRAINT fk_support_history_performer FOREIGN KEY (performed_by_staff_id) REFERENCES staff(staff_id) ON DELETE RESTRICT;
ALTER TABLE point_restore_request ADD CONSTRAINT fk_restore_requester FOREIGN KEY (requester_user_id) REFERENCES app_user(app_user_id) ON DELETE RESTRICT;
ALTER TABLE point_restore_request ADD CONSTRAINT fk_restore_cred_history FOREIGN KEY (credibility_history_id) REFERENCES credibility_history(history_id) ON DELETE RESTRICT;
ALTER TABLE point_restore_request ADD CONSTRAINT fk_restore_support_history FOREIGN KEY (support_point_history_id) REFERENCES support_point_history(support_point_history_id) ON DELETE RESTRICT;
ALTER TABLE point_restore_request ADD CONSTRAINT fk_restore_reviewer FOREIGN KEY (reviewed_by_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;
ALTER TABLE support_point_history ADD CONSTRAINT fk_support_history_restore_request FOREIGN KEY (source_restore_request_id) REFERENCES point_restore_request(restore_request_id) ON DELETE RESTRICT;
ALTER TABLE ai_chat_log ADD CONSTRAINT fk_ai_chat_user FOREIGN KEY (user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE;
ALTER TABLE ai_analysis_result ADD CONSTRAINT fk_ai_target_user FOREIGN KEY (target_app_user_id) REFERENCES app_user(app_user_id) ON DELETE SET NULL;
ALTER TABLE ai_analysis_result ADD CONSTRAINT fk_ai_target_staff FOREIGN KEY (target_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;
ALTER TABLE ai_analysis_result ADD CONSTRAINT fk_ai_checkpoint FOREIGN KEY (checkpoint_id) REFERENCES checkpoint(checkpoint_id) ON DELETE SET NULL;
ALTER TABLE ai_analysis_result ADD CONSTRAINT fk_ai_route FOREIGN KEY (route_id) REFERENCES dangerous_route(route_id) ON DELETE SET NULL;
ALTER TABLE ai_analysis_result ADD CONSTRAINT fk_ai_zone FOREIGN KEY (zone_id) REFERENCES danger_zone(zone_id) ON DELETE SET NULL;
ALTER TABLE ai_analysis_result ADD CONSTRAINT fk_ai_comment FOREIGN KEY (comment_id) REFERENCES comment(comment_id) ON DELETE SET NULL;
ALTER TABLE ai_analysis_result ADD CONSTRAINT fk_ai_reviewer FOREIGN KEY (reviewed_by_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;
ALTER TABLE system_activity_log ADD CONSTRAINT fk_activity_app_actor FOREIGN KEY (actor_app_user_id) REFERENCES app_user(app_user_id) ON DELETE SET NULL;
ALTER TABLE system_activity_log ADD CONSTRAINT fk_activity_staff_actor FOREIGN KEY (actor_staff_id) REFERENCES staff(staff_id) ON DELETE SET NULL;

-- Production indexes
-- EF relationship/query indexes retained alongside the hand-tuned production indexes below.
CREATE INDEX "IX_additional_rescue_request_requesting_supporter_user_id" ON additional_rescue_request (requesting_supporter_user_id);
CREATE INDEX "IX_ai_analysis_result_checkpoint_id" ON ai_analysis_result (checkpoint_id);
CREATE INDEX "IX_ai_analysis_result_comment_id" ON ai_analysis_result (comment_id);
CREATE INDEX "IX_ai_analysis_result_reviewed_by_staff_id" ON ai_analysis_result (reviewed_by_staff_id);
CREATE INDEX "IX_ai_analysis_result_route_id" ON ai_analysis_result (route_id);
CREATE INDEX "IX_ai_analysis_result_target_app_user_id" ON ai_analysis_result (target_app_user_id);
CREATE INDEX "IX_ai_analysis_result_target_staff_id" ON ai_analysis_result (target_staff_id);
CREATE INDEX "IX_ai_analysis_result_zone_id" ON ai_analysis_result (zone_id);
CREATE INDEX "IX_auth_token_app_user_id" ON auth_token (app_user_id);
CREATE INDEX "IX_auth_token_staff_id" ON auth_token (staff_id);
CREATE INDEX "IX_checkpoint_created_by_app_user_id" ON checkpoint (created_by_app_user_id);
CREATE INDEX "IX_checkpoint_created_by_staff_id" ON checkpoint (created_by_staff_id);
CREATE INDEX "IX_checkpoint_reviewed_by_staff_id" ON checkpoint (reviewed_by_staff_id);
CREATE INDEX "IX_comment_author_user_id" ON comment (author_user_id);
CREATE INDEX ix_comment_checkpoint_published ON comment (checkpoint_id, status, created_at DESC)
    WHERE checkpoint_id IS NOT NULL AND status = 'published';
CREATE INDEX "IX_comment_parent_comment_id" ON comment (parent_comment_id);
CREATE INDEX ix_comment_route_published ON comment (route_id, status, created_at DESC)
    WHERE route_id IS NOT NULL AND status = 'published';
CREATE INDEX ix_comment_zone_published ON comment (zone_id, status, created_at DESC)
    WHERE zone_id IS NOT NULL AND status = 'published';
CREATE INDEX "IX_contact_linked_user_id" ON contact (linked_user_id);
CREATE INDEX "IX_credibility_history_rule_id" ON credibility_history (rule_id);
CREATE INDEX "IX_credibility_history_violation_record_id" ON credibility_history (violation_record_id);
CREATE INDEX "IX_credibility_restriction_rule_updated_by_staff_id" ON credibility_restriction_rule (updated_by_staff_id);
CREATE INDEX "IX_credibility_rule_created_by_staff_id" ON credibility_rule (created_by_staff_id);
CREATE INDEX "IX_danger_zone_created_by_staff_id" ON danger_zone (created_by_staff_id);
CREATE INDEX "IX_danger_zone_checkpoint_checkpoint_id" ON danger_zone_checkpoint (checkpoint_id);
CREATE INDEX "IX_dangerous_route_created_by_app_user_id" ON dangerous_route (created_by_app_user_id);
CREATE INDEX "IX_dangerous_route_created_by_staff_id" ON dangerous_route (created_by_staff_id);
CREATE INDEX "IX_dangerous_route_reviewed_by_staff_id" ON dangerous_route (reviewed_by_staff_id);
CREATE INDEX "IX_ekyc_verification_reviewed_by_staff_id" ON ekyc_verification (reviewed_by_staff_id);
CREATE INDEX "IX_evidence_access_audit_log_evidence_access_grant_id" ON evidence_access_audit_log (evidence_access_grant_id);
CREATE INDEX "IX_notification_created_by_app_user_id" ON notification (created_by_app_user_id);
CREATE INDEX "IX_notification_created_by_staff_id" ON notification (created_by_staff_id);
CREATE INDEX "IX_penalty_created_by_staff_id" ON penalty (created_by_staff_id);
CREATE INDEX "IX_point_restore_request_credibility_history_id" ON point_restore_request (credibility_history_id);
CREATE INDEX "IX_point_restore_request_requester_user_id" ON point_restore_request (requester_user_id);
CREATE INDEX "IX_point_restore_request_reviewed_by_staff_id" ON point_restore_request (reviewed_by_staff_id);
CREATE INDEX "IX_point_restore_request_support_point_history_id" ON point_restore_request (support_point_history_id);
CREATE INDEX "IX_report_checkpoint_id" ON report (checkpoint_id);
CREATE INDEX ix_report_comment_status ON report (comment_id, status, reporter_user_id)
    WHERE comment_id IS NOT NULL;
CREATE INDEX "IX_report_reported_app_user_id" ON report (reported_app_user_id);
CREATE INDEX "IX_report_reported_staff_id" ON report (reported_staff_id);
CREATE INDEX "IX_report_reporter_user_id" ON report (reporter_user_id);
CREATE INDEX "IX_report_reviewed_by_staff_id" ON report (reviewed_by_staff_id);
CREATE INDEX "IX_report_route_id" ON report (route_id);
CREATE INDEX "IX_report_zone_id" ON report (zone_id);
CREATE INDEX "IX_rescue_request_additional_rescue_request_id" ON rescue_request (additional_rescue_request_id);
CREATE INDEX "IX_rescue_request_dispatcher_staff_id" ON rescue_request (dispatcher_staff_id);
CREATE INDEX "IX_sos_completion_confirmation_initiated_by_rescue_request_id" ON sos_completion_confirmation (initiated_by_rescue_request_id);
CREATE INDEX "IX_sos_extension_device_owner_user_id" ON sos_extension_device (owner_user_id);
CREATE INDEX "IX_sos_request_extension_device_id" ON sos_request (extension_device_id);
CREATE INDEX "IX_sos_request_shortcut_id" ON sos_request (shortcut_id);
CREATE INDEX "IX_staff_created_by_staff_id" ON staff (created_by_staff_id);
CREATE INDEX "IX_support_point_history_performed_by_staff_id" ON support_point_history (performed_by_staff_id);
CREATE INDEX "IX_supporter_registration_reviewed_by_staff_id" ON supporter_registration (reviewed_by_staff_id);
CREATE INDEX "IX_system_activity_log_actor_app_user_id" ON system_activity_log (actor_app_user_id);
CREATE INDEX "IX_system_activity_log_actor_staff_id" ON system_activity_log (actor_staff_id);
CREATE INDEX "IX_violation_record_behavior_id" ON violation_record (behavior_id);
CREATE INDEX "IX_violation_record_handled_by_staff_id" ON violation_record (handled_by_staff_id);
CREATE INDEX "IX_violation_record_penalty_id_behavior_id" ON violation_record (penalty_id, behavior_id);
CREATE INDEX "IX_violation_record_source_report_id" ON violation_record (source_report_id);

CREATE INDEX ix_app_user_address_codes
    ON app_user (province_code, commune_code, user_type, status);
CREATE INDEX ix_auth_token_active_expiry ON auth_token (expires_at) WHERE used_at IS NULL;
CREATE INDEX ix_login_device_user ON login_device (app_user_id) WHERE revoked_at IS NULL;
CREATE INDEX ix_login_device_staff ON login_device (staff_id) WHERE revoked_at IS NULL;
CREATE INDEX ix_login_device_active_push ON login_device (app_user_id)
    WHERE push_token IS NOT NULL AND revoked_at IS NULL;
CREATE INDEX ix_supporter_presence_online ON supporter_presence (supporter_user_id, last_heartbeat_at DESC) WHERE disconnected_at IS NULL;
CREATE UNIQUE INDEX ux_supporter_presence_connection ON supporter_presence (connection_id);
CREATE INDEX ix_ekyc_user_status ON ekyc_verification (app_user_id, status);
CREATE UNIQUE INDEX ux_ekyc_document_fingerprint ON ekyc_verification (document_fingerprint)
    WHERE document_fingerprint IS NOT NULL;
CREATE INDEX ix_circle_owner ON safety_circle (owner_user_id);
CREATE INDEX ix_circle_member_user_status ON safety_circle_member (member_user_id, status);
CREATE INDEX ix_contact_owner_priority ON contact (owner_user_id, priority_order);
CREATE INDEX ix_shortcut_user_enabled ON sos_shortcut (user_id) WHERE is_enabled;
CREATE INDEX ix_sos_requester_status ON sos_request (requester_user_id, status);
CREATE INDEX ix_sos_active ON sos_request (status, triggered_at) WHERE status IN ('pending', 'active', 'pending_confirmation');
CREATE INDEX ix_sos_location ON sos_request USING gist (location);
CREATE INDEX ix_sos_last_location ON sos_request USING gist (last_location);
CREATE INDEX ix_app_user_available_support_location ON app_user USING gist (support_location)
WHERE is_available_for_support = true AND support_location IS NOT NULL;
CREATE INDEX ix_rescue_sos_status ON rescue_request (sos_request_id, status);
CREATE INDEX ix_app_user_supporter_suspended_until ON app_user (supporter_suspended_until) WHERE supporter_suspended_until IS NOT NULL;
CREATE INDEX ix_rescue_supporter_status ON rescue_request (supporter_user_id, status);
CREATE INDEX ix_rescue_supporter_assigned_at ON rescue_request (supporter_user_id, assigned_at DESC);
CREATE INDEX ix_rescue_pending_review_submitted ON rescue_request (completion_submitted_at, rescue_request_id)
    WHERE reward_review_status = 'pending';
CREATE INDEX ix_additional_rescue_sos ON additional_rescue_request (sos_request_id);
CREATE UNIQUE INDEX ux_additional_rescue_active_request
    ON additional_rescue_request (requesting_rescue_request_id)
    WHERE status = 'active';
CREATE UNIQUE INDEX ux_sos_completion_attempt
    ON sos_completion_confirmation (sos_request_id, attempt_number);
CREATE UNIQUE INDEX ux_sos_completion_pending
    ON sos_completion_confirmation (sos_request_id) WHERE status = 'pending';
CREATE INDEX ix_sos_completion_expiry
    ON sos_completion_confirmation (status, expires_at) WHERE status = 'pending';
CREATE INDEX ix_evidence_owner ON evidence (owner_user_id, created_at DESC);
CREATE INDEX ix_evidence_sos ON evidence (sos_request_id);
CREATE UNIQUE INDEX uq_evidence_one_active_version ON evidence (evidence_group_id) WHERE version_status = 'ACTIVE';
CREATE INDEX ix_evidence_hidden_retention ON evidence (hidden_at)
    WHERE version_status = 'HIDDEN' AND deleted_at IS NULL;
CREATE INDEX ix_evidence_deleted_retention ON evidence (deleted_at)
    WHERE deleted_at IS NOT NULL;
CREATE INDEX ix_evidence_attachment_evidence ON evidence_attachment (evidence_id, sort_order);
CREATE UNIQUE INDEX uq_evidence_attachment_one_audio ON evidence_attachment (evidence_id) WHERE media_type = 'audio';
CREATE INDEX ix_checkpoint_location ON checkpoint USING gist (location);
CREATE INDEX ix_checkpoint_status_risk ON checkpoint (status, risk_level);
CREATE INDEX ix_checkpoint_visibility_status ON checkpoint (visibility, status);
CREATE INDEX ix_checkpoint_expires_at ON checkpoint (expires_at);
CREATE UNIQUE INDEX ux_checkpoint_client_request_id ON checkpoint (client_request_id)
    WHERE client_request_id IS NOT NULL;
CREATE INDEX ix_route_geometry ON dangerous_route USING gist (path_geometry);
CREATE INDEX ix_route_status_risk ON dangerous_route (status, risk_level);
CREATE INDEX ix_route_visibility_status ON dangerous_route (visibility, status);
CREATE INDEX ix_route_active_expiry ON dangerous_route (expires_at) WHERE status = 'approved';
CREATE INDEX ix_zone_geometry ON danger_zone USING gist (boundary_geometry);
CREATE INDEX ix_zone_status_risk ON danger_zone (status, risk_level);
CREATE INDEX ix_zone_active_expiry ON danger_zone (expires_at) WHERE status = 'approved';
CREATE INDEX ix_comment_checkpoint ON comment (checkpoint_id, created_at DESC);
CREATE INDEX ix_comment_route ON comment (route_id, created_at DESC);
CREATE INDEX ix_comment_zone ON comment (zone_id, created_at DESC);
CREATE INDEX ix_report_status ON report (status, created_at);
CREATE INDEX ix_report_sos ON report (sos_request_id, created_at DESC, report_id DESC)
    WHERE sos_request_id IS NOT NULL;
CREATE INDEX ix_notification_expiry ON notification (expires_at);
CREATE INDEX ix_notification_scheduled_due ON notification (lifecycle_status, scheduled_at)
    WHERE lifecycle_status = 'scheduled';
CREATE INDEX ix_notification_created_by_staff
    ON notification (created_by_staff_id, created_at DESC)
    WHERE created_by_staff_id IS NOT NULL;
CREATE INDEX ix_notification_created_visible
    ON notification (created_by_staff_id, created_at DESC)
    WHERE created_by_staff_id IS NOT NULL AND is_hidden_by_creator = false;
CREATE INDEX ix_recipient_app_unread ON notification_recipient (app_user_id) WHERE read_at IS NULL AND is_hidden = false;
CREATE INDEX ix_recipient_staff_unread ON notification_recipient (staff_id) WHERE read_at IS NULL AND is_hidden = false;
CREATE UNIQUE INDEX uq_credibility_restriction_rule_scope
    ON credibility_restriction_rule (action_code, min_score, max_score);
CREATE INDEX ix_credibility_restriction_rule_effective
    ON credibility_restriction_rule (action_code, is_active, effective_from);
CREATE UNIQUE INDEX uq_credibility_restriction_history_version
    ON credibility_restriction_rule_history (restriction_rule_id, new_version);
CREATE INDEX "IX_credibility_restriction_rule_history_notification_id"
    ON credibility_restriction_rule_history (notification_id);
CREATE INDEX "IX_credibility_restriction_rule_history_updated_by_staff_id"
    ON credibility_restriction_rule_history (updated_by_staff_id);
CREATE UNIQUE INDEX uq_feature_usage_request
    ON feature_usage_event (user_id, feature_code, request_id);
CREATE INDEX ix_feature_usage_sliding_window
    ON feature_usage_event (user_id, feature_code, occurred_at);
CREATE INDEX ix_violation_user_status ON violation_record (user_id, status);
CREATE UNIQUE INDEX ux_penalty_one_active_per_behavior
    ON penalty (behavior_id)
    WHERE is_active = true;
CREATE INDEX ix_cred_history_user_created ON credibility_history (user_id, created_at DESC);
CREATE INDEX ix_support_history_user_created ON support_point_history (supporter_user_id, created_at DESC);
CREATE INDEX ix_support_history_rescue ON support_point_history (rescue_request_id);
CREATE INDEX ix_support_history_violation ON support_point_history (violation_record_id);
CREATE INDEX ix_support_history_restore ON support_point_history (source_restore_request_id);
CREATE UNIQUE INDEX ux_support_history_one_violation ON support_point_history (violation_record_id);
CREATE UNIQUE INDEX ux_support_history_one_restore ON support_point_history (source_restore_request_id);
CREATE UNIQUE INDEX ux_support_history_rescue_event
    ON support_point_history (rescue_request_id, event_type)
    WHERE event_type = 'rescue_reward';
CREATE INDEX ix_restore_request_status ON point_restore_request (status, created_at);
CREATE INDEX ix_supporter_registration_type_status_submitted
    ON supporter_registration (application_type, status, submitted_at DESC);
CREATE UNIQUE INDEX ux_restore_request_pending_cred_history
    ON point_restore_request(requester_user_id, credibility_history_id)
    WHERE status = 'pending' AND credibility_history_id IS NOT NULL;
CREATE UNIQUE INDEX ux_restore_request_pending_support_history
    ON point_restore_request(requester_user_id, support_point_history_id)
    WHERE status = 'pending' AND support_point_history_id IS NOT NULL;
CREATE INDEX ix_ai_chat_user_session ON ai_chat_log (user_id, session_key, created_at);
CREATE UNIQUE INDEX ux_ai_analysis_report_id ON ai_analysis_result (report_id) WHERE report_id IS NOT NULL;
CREATE INDEX ix_ai_analysis_review_status ON ai_analysis_result (review_status, created_at);
CREATE INDEX ix_activity_entity ON system_activity_log (entity_type, entity_id, created_at DESC);
CREATE INDEX ix_activity_created_at ON system_activity_log (created_at DESC);

-- One active rescue assignment per SOS/supporter pair; historical reassignment remains allowed.
CREATE UNIQUE INDEX ux_open_rescue_assignment
ON rescue_request (sos_request_id, supporter_user_id)
WHERE status IN ('pending', 'accepted', 'en_route', 'arrived', 'reserved', 'pending_review');

-- Exactly one primary Supporter may own an active SOS. Additional Supporters
-- are linked through additional_rescue_request_id and are not limited by this index.
CREATE UNIQUE INDEX ux_active_primary_rescue_per_sos
ON rescue_request (sos_request_id)
WHERE additional_rescue_request_id IS NULL
  AND status IN ('pending', 'accepted', 'en_route', 'arrived', 'reserved', 'pending_review');

-- A Supporter remains reserved while the Customer has not confirmed completion.
UPDATE rescue_request AS rescue
SET status = 'cancelled',
    cancel_reason = COALESCE(
        NULLIF(btrim(rescue.cancel_reason), ''),
        'The SOS request is no longer active.'),
    cancelled_at = COALESCE(
        rescue.cancelled_at,
        rescue.completed_at,
        rescue.responded_at,
        rescue.assigned_at)
FROM sos_request AS sos
WHERE sos.sos_request_id = rescue.sos_request_id
  AND rescue.status IN ('pending', 'accepted', 'en_route', 'arrived', 'reserved')
  AND sos.status NOT IN ('pending', 'active', 'pending_confirmation');

CREATE UNIQUE INDEX ux_active_rescue_per_supporter
ON rescue_request (supporter_user_id)
WHERE status IN ('pending', 'accepted', 'en_route', 'arrived', 'reserved');

-- Update timestamps for mutable tables.
CREATE TRIGGER trg_app_user_updated_at BEFORE UPDATE ON app_user FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_staff_updated_at BEFORE UPDATE ON staff FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_safety_circle_updated_at BEFORE UPDATE ON safety_circle FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_circle_member_updated_at BEFORE UPDATE ON safety_circle_member FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_contact_updated_at BEFORE UPDATE ON contact FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_shortcut_updated_at BEFORE UPDATE ON sos_shortcut FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_checkpoint_updated_at BEFORE UPDATE ON checkpoint FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_route_updated_at BEFORE UPDATE ON dangerous_route FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_zone_updated_at BEFORE UPDATE ON danger_zone FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_comment_updated_at BEFORE UPDATE ON comment FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_evidence_password_updated_at BEFORE UPDATE ON evidence_password FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_cred_rule_updated_at BEFORE UPDATE ON credibility_rule FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_cred_restriction_updated_at BEFORE UPDATE ON credibility_restriction_rule FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_violation_behavior_updated_at BEFORE UPDATE ON violation_behavior FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_penalty_updated_at BEFORE UPDATE ON penalty FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER trg_performance_updated_at BEFORE UPDATE ON supporter_performance FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();



COMMIT;

-- Post-migration verification:
-- SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public';
-- SELECT count(*) FROM information_schema.table_constraints WHERE constraint_type = 'FOREIGN KEY';
-- SELECT postgis_full_version();
