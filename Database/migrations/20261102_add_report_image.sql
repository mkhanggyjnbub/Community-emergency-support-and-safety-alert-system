-- Prepared only; run manually after 20261102_add_sos_report_target.sql.
BEGIN;
SET LOCAL lock_timeout = '5s';
ALTER TABLE public.report ADD COLUMN IF NOT EXISTS image_url text;
COMMENT ON COLUMN public.report.image_url IS 'Optional Cloudinary report image; null when no image is attached.';
COMMIT;
SELECT column_name, data_type, is_nullable FROM information_schema.columns
WHERE table_schema = 'public' AND table_name = 'report' AND column_name = 'image_url';
