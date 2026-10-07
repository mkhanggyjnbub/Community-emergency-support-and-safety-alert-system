BEGIN;

ALTER TABLE checkpoint
    ADD COLUMN IF NOT EXISTS client_request_id uuid,
    ADD COLUMN IF NOT EXISTS image_file_name varchar(255),
    ADD COLUMN IF NOT EXISTS image_owner_id uuid;

CREATE UNIQUE INDEX IF NOT EXISTS ux_checkpoint_client_request_id
    ON checkpoint (client_request_id)
    WHERE client_request_id IS NOT NULL;

COMMIT;
