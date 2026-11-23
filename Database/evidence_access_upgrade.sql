BEGIN;

ALTER TABLE auth_token ADD COLUMN IF NOT EXISTS context_id uuid;
ALTER TABLE auth_token DROP CONSTRAINT IF EXISTS auth_token_purpose_check;
ALTER TABLE auth_token ADD CONSTRAINT auth_token_purpose_check CHECK (
    purpose IN ('ACCESS_TOKEN', 'REFRESH_TOKEN', 'email_verification', 'password_reset',
        'evidence_recovery', 'evidence_access_approval', 'otp'));

CREATE TABLE IF NOT EXISTS evidence_access_request (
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

CREATE TABLE IF NOT EXISTS evidence_access_request_item (
    evidence_access_request_item_id uuid PRIMARY KEY DEFAULT uuidv7(),
    evidence_access_request_id uuid NOT NULL REFERENCES evidence_access_request(evidence_access_request_id) ON DELETE CASCADE,
    evidence_id uuid NOT NULL REFERENCES evidence(evidence_id) ON DELETE RESTRICT,
    UNIQUE (evidence_access_request_id, evidence_id)
);

CREATE TABLE IF NOT EXISTS evidence_access_grant (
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

CREATE TABLE IF NOT EXISTS evidence_access_audit_log (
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

CREATE INDEX IF NOT EXISTS ix_evidence_access_request_user_status
    ON evidence_access_request (target_user_id, status, created_at DESC);
CREATE INDEX IF NOT EXISTS ix_evidence_access_request_admin
    ON evidence_access_request (requested_by_staff_id, created_at DESC);
CREATE INDEX IF NOT EXISTS ix_evidence_access_grant_admin_expiry
    ON evidence_access_grant (granted_to_staff_id, expires_at DESC);
CREATE INDEX IF NOT EXISTS ix_evidence_access_audit_request
    ON evidence_access_audit_log (evidence_access_request_id, created_at);
CREATE INDEX IF NOT EXISTS ix_auth_token_evidence_access_context
    ON auth_token (app_user_id, context_id, created_at DESC)
    WHERE purpose = 'evidence_access_approval';

COMMIT;
