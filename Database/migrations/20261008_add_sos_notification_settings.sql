-- Run in the Neon SQL Editor against the database used by SOS.API.
-- Incremental upgrade for existing databases; production_migration.sql is
-- intended only for an empty database.
-- Match the current AppUser/SosShortcut mappings and creation schema.
BEGIN;

ALTER TABLE public.app_user
    ADD COLUMN IF NOT EXISTS notify_safety_circle boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS use_contact_settings boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS sos_settings_updated_at timestamptz NOT NULL DEFAULT clock_timestamp();

-- NULL means the shortcut inherits the corresponding main SOS setting.
ALTER TABLE public.sos_shortcut
    ADD COLUMN IF NOT EXISTS notify_safety_circle boolean,
    ADD COLUMN IF NOT EXISTS use_contact_settings boolean;

COMMENT ON COLUMN public.app_user.notify_safety_circle IS
    'Whether the main SOS flow notifies accepted Safety Circle participants.';
COMMENT ON COLUMN public.app_user.use_contact_settings IS
    'Whether the main SOS flow uses SMS and call channels configured in Contact Setting.';
COMMENT ON COLUMN public.sos_shortcut.notify_safety_circle IS
    'Whether this shortcut notifies accepted Safety Circle participants; NULL inherits the main SOS setting.';
COMMENT ON COLUMN public.sos_shortcut.use_contact_settings IS
    'Whether this shortcut uses SMS and call channels configured in Contact Setting; NULL inherits the main SOS setting.';

COMMIT;

-- Verify all five columns, including their nullability and defaults.
SELECT table_name, column_name, data_type, is_nullable, column_default
FROM information_schema.columns
WHERE table_schema = 'public'
  AND (
      (table_name = 'app_user'
       AND column_name IN (
           'notify_safety_circle',
           'use_contact_settings',
           'sos_settings_updated_at'
       ))
      OR (table_name = 'sos_shortcut'
          AND column_name IN ('notify_safety_circle', 'use_contact_settings'))
  )
ORDER BY table_name, column_name;
