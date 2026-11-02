ALTER TABLE checkpoint
    ADD COLUMN IF NOT EXISTS visibility varchar(20) NOT NULL DEFAULT 'public';

ALTER TABLE dangerous_route
    ADD COLUMN IF NOT EXISTS visibility varchar(20) NOT NULL DEFAULT 'public';

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'ck_checkpoint_visibility'
    ) THEN
        ALTER TABLE checkpoint
            ADD CONSTRAINT ck_checkpoint_visibility
            CHECK (visibility IN ('public', 'private'));
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'ck_route_visibility'
    ) THEN
        ALTER TABLE dangerous_route
            ADD CONSTRAINT ck_route_visibility
            CHECK (visibility IN ('public', 'private'));
    END IF;
END $$;

CREATE INDEX IF NOT EXISTS ix_checkpoint_visibility_status
    ON checkpoint (visibility, status);

CREATE INDEX IF NOT EXISTS ix_route_visibility_status
    ON dangerous_route (visibility, status);
