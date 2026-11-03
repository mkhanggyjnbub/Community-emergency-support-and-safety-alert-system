ALTER TABLE checkpoint
    ADD COLUMN IF NOT EXISTS expires_at timestamptz;

CREATE INDEX IF NOT EXISTS ix_checkpoint_expires_at
    ON checkpoint (expires_at);
