-- Public map warnings must expire so safety verification and automatic hiding
-- always have a finite lifecycle. Existing records receive a 24-hour lifetime
-- from their last update; records already older than that become inactive.

UPDATE checkpoint
SET expires_at = updated_at + INTERVAL '24 hours'
WHERE visibility = 'public'
  AND expires_at IS NULL;

UPDATE dangerous_route
SET expires_at = updated_at + INTERVAL '24 hours'
WHERE visibility = 'public'
  AND expires_at IS NULL;

UPDATE danger_zone
SET expires_at = updated_at + INTERVAL '24 hours'
WHERE expires_at IS NULL;

ALTER TABLE danger_zone
    ALTER COLUMN expires_at SET NOT NULL;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'ck_checkpoint_public_expiration_required'
    ) THEN
        ALTER TABLE checkpoint
            ADD CONSTRAINT ck_checkpoint_public_expiration_required
            CHECK (visibility <> 'public' OR expires_at IS NOT NULL);
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'ck_dangerous_route_public_expiration_required'
    ) THEN
        ALTER TABLE dangerous_route
            ADD CONSTRAINT ck_dangerous_route_public_expiration_required
            CHECK (visibility <> 'public' OR expires_at IS NOT NULL);
    END IF;

END $$;
