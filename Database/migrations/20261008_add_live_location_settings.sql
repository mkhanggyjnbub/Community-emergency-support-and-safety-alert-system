-- Run in the Neon SQL Editor against the database used by SOS.API.
-- Incremental upgrade for existing databases; production_migration.sql is
-- intended only for an empty database.
-- Match the existing AppUser/SosShortcut mappings and creation schema.
BEGIN;

ALTER TABLE public.app_user
    ADD COLUMN IF NOT EXISTS share_live_location boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS sos_settings_updated_at timestamptz NOT NULL DEFAULT clock_timestamp();

-- NULL means the shortcut inherits the main SOS setting.
ALTER TABLE public.sos_shortcut
    ADD COLUMN IF NOT EXISTS share_live_location boolean;

COMMIT;

-- Verify all three columns, including their nullability and defaults.
SELECT table_name, column_name, data_type, is_nullable, column_default
FROM information_schema.columns
WHERE table_schema = 'public'
  AND (
      (table_name = 'app_user'
       AND column_name IN ('share_live_location', 'sos_settings_updated_at'))
      OR (table_name = 'sos_shortcut' AND column_name = 'share_live_location')
  )
ORDER BY table_name, column_name;
