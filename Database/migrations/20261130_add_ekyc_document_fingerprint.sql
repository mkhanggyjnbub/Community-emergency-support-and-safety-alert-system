BEGIN;

ALTER TABLE ekyc_verification
    ADD COLUMN IF NOT EXISTS document_fingerprint bytea;

CREATE UNIQUE INDEX IF NOT EXISTS ux_ekyc_document_fingerprint
    ON ekyc_verification (document_fingerprint)
    WHERE document_fingerprint IS NOT NULL;

COMMIT;
