ALTER TABLE checkpoint
    DROP CONSTRAINT IF EXISTS ck_checkpoint_public_expiration_required;

ALTER TABLE dangerous_route
    DROP CONSTRAINT IF EXISTS ck_dangerous_route_public_expiration_required;

ALTER TABLE danger_zone
    ALTER COLUMN expires_at DROP NOT NULL;
