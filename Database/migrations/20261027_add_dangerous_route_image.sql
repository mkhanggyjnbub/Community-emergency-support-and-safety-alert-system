-- Run in the Neon SQL Editor against the database used by SOS.API.
-- Adds image metadata required by Dangerous Route Management.
BEGIN;

ALTER TABLE public.dangerous_route
    ADD COLUMN IF NOT EXISTS image_file_name varchar(255),
    ADD COLUMN IF NOT EXISTS image_owner_id uuid;

COMMIT;

SELECT table_name, column_name, data_type, is_nullable
FROM information_schema.columns
WHERE table_schema = 'public'
  AND table_name = 'dangerous_route'
  AND column_name IN ('image_file_name', 'image_owner_id')
ORDER BY column_name;
