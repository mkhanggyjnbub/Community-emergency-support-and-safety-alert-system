BEGIN;

CREATE TABLE IF NOT EXISTS supporter_presence (
    presence_id uuid PRIMARY KEY DEFAULT uuidv7(),
    supporter_user_id uuid NOT NULL,
    connection_id varchar(200) NOT NULL,
    connected_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    last_heartbeat_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    disconnected_at timestamptz,
    CONSTRAINT fk_supporter_presence_user
        FOREIGN KEY (supporter_user_id)
        REFERENCES app_user(app_user_id)
        ON DELETE CASCADE
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_supporter_presence_connection
    ON supporter_presence (connection_id);

CREATE INDEX IF NOT EXISTS ix_supporter_presence_online
    ON supporter_presence (supporter_user_id, last_heartbeat_at DESC)
    WHERE disconnected_at IS NULL;

COMMENT ON TABLE supporter_presence IS
    'SignalR reachability leases for Supporters. Presence never changes rescue assignment status.';

COMMIT;
