-- Run this script in the Neon SQL Editor for an existing database.
-- notify_contacts controls notifications sent to Supporters.
-- use_contact_settings controls SMS/calls configured in Contact Setting.
BEGIN;

ALTER TABLE public.app_user
    ADD COLUMN IF NOT EXISTS use_contact_settings boolean NOT NULL DEFAULT true,
    ALTER COLUMN notify_contacts SET DEFAULT false,
    ALTER COLUMN notify_contacts SET NOT NULL;

ALTER TABLE public.sos_shortcut
    ADD COLUMN IF NOT EXISTS use_contact_settings boolean,
    ALTER COLUMN notify_contacts DROP DEFAULT,
    ALTER COLUMN notify_contacts DROP NOT NULL;

-- The column previously represented another behavior. Reset existing values
-- so Supporter notifications start disabled after this semantic change.
UPDATE public.app_user
SET notify_contacts = false;

UPDATE public.sos_shortcut
SET notify_contacts = NULL;

-- Remove shortcut-level channel columns from the earlier draft. SMS and call
-- remain configured per emergency contact in public.contact.
ALTER TABLE public.sos_shortcut
    DROP COLUMN IF EXISTS sms_enabled,
    DROP COLUMN IF EXISTS call_enabled;

COMMENT ON COLUMN public.app_user.notify_contacts IS
    'Whether the main SOS flow publishes notifications to Supporters.';
COMMENT ON COLUMN public.app_user.use_contact_settings IS
    'Whether the main SOS flow uses SMS and call channels configured in Contact Setting.';
COMMENT ON COLUMN public.sos_shortcut.notify_contacts IS
    'Whether this shortcut publishes an SOS notification to Supporters; NULL inherits the main SOS setting.';
COMMENT ON COLUMN public.sos_shortcut.use_contact_settings IS
    'Whether this shortcut uses SMS and call channels configured in Contact Setting; NULL inherits the main SOS setting.';

COMMIT;

-- Verify the final SOS setting columns and their nullability/defaults.
SELECT
    table_name,
    column_name,
    data_type,
    is_nullable,
    column_default
FROM information_schema.columns
WHERE table_schema = 'public'
  AND table_name IN ('app_user', 'sos_shortcut')
  AND column_name IN (
      'notify_contacts',
      'use_contact_settings'
  )
ORDER BY table_name, column_name;
