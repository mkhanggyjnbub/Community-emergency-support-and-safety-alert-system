-- Apply to existing databases before deploying the retention worker.
ALTER TABLE evidence ADD COLUMN IF NOT EXISTS hidden_at timestamptz;

-- Existing hidden versions inherit the creation time of their successor.
UPDATE evidence old_version
SET hidden_at = successor.created_at
FROM evidence successor
WHERE old_version.evidence_group_id = successor.evidence_group_id
  AND successor.version_number = old_version.version_number + 1
  AND old_version.version_status = 'HIDDEN'
  AND old_version.hidden_at IS NULL;

CREATE TABLE IF NOT EXISTS evidence_file_deletion (
    owner_user_id uuid NOT NULL,
    file_name varchar(128) NOT NULL,
    queued_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    PRIMARY KEY (owner_user_id, file_name)
);

CREATE INDEX IF NOT EXISTS ix_evidence_hidden_retention
    ON evidence (hidden_at) WHERE version_status = 'HIDDEN' AND deleted_at IS NULL;
CREATE INDEX IF NOT EXISTS ix_evidence_deleted_retention
    ON evidence (deleted_at) WHERE deleted_at IS NOT NULL;
