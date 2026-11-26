ALTER TABLE app_user ADD COLUMN IF NOT EXISTS suspended_from timestamptz;
