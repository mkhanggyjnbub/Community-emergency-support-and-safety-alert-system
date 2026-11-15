BEGIN;

ALTER TABLE sos_request
    ADD COLUMN IF NOT EXISTS close_reason_code varchar(30),
    ADD COLUMN IF NOT EXISTS close_reason_detail text;

ALTER TABLE sos_request
    DROP CONSTRAINT IF EXISTS ck_sos_close_reason_code;

ALTER TABLE sos_request
    ADD CONSTRAINT ck_sos_close_reason_code
    CHECK (close_reason_code IS NULL OR close_reason_code IN ('safe', 'accidental', 'other'));

ALTER TABLE sos_request
    DROP CONSTRAINT IF EXISTS ck_sos_close_reason_detail;

ALTER TABLE sos_request
    ADD CONSTRAINT ck_sos_close_reason_detail
    CHECK (
        close_reason_code IS DISTINCT FROM 'other'
        OR NULLIF(btrim(close_reason_detail), '') IS NOT NULL
    );

COMMIT;
