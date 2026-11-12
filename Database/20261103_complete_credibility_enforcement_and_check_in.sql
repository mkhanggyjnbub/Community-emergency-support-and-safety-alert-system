BEGIN;

UPDATE app_user
SET credibility_score = LEAST(100, GREATEST(0, credibility_score));

ALTER TABLE app_user
    ADD COLUMN IF NOT EXISTS suspended_until timestamptz,
    ADD COLUMN IF NOT EXISTS suspension_is_permanent boolean NOT NULL DEFAULT false;

ALTER TABLE app_user
    DROP CONSTRAINT IF EXISTS ck_app_user_credibility_score;
ALTER TABLE app_user
    ADD CONSTRAINT ck_app_user_credibility_score
    CHECK (credibility_score BETWEEN 0 AND 100);

ALTER TABLE penalty
    ADD COLUMN IF NOT EXISTS is_permanent_suspension boolean NOT NULL DEFAULT false;

ALTER TABLE penalty
    DROP CONSTRAINT IF EXISTS ck_penalty_credibility_deduction;
ALTER TABLE penalty
    ADD CONSTRAINT ck_penalty_credibility_deduction
    CHECK (credibility_deduction BETWEEN 0 AND 100);

ALTER TABLE penalty
    DROP CONSTRAINT IF EXISTS ck_penalty_permanent_suspension;
ALTER TABLE penalty
    ADD CONSTRAINT ck_penalty_permanent_suspension
    CHECK (NOT is_permanent_suspension OR suspension_minutes = 0);

ALTER TABLE violation_record
    ADD COLUMN IF NOT EXISTS applied_permanent_suspension boolean NOT NULL DEFAULT false;

UPDATE penalty AS p
SET is_permanent_suspension = true,
    suspension_minutes = 0,
    updated_at = clock_timestamp()
FROM violation_behavior AS b
WHERE b.behavior_id = p.behavior_id
  AND b.behavior_code = 'GENERAL_IDENTITY_FRAUD'
  AND p.is_active = true;

WITH ranked_active_penalties AS (
    SELECT penalty_id,
           row_number() OVER (
               PARTITION BY behavior_id
               ORDER BY updated_at DESC, penalty_id DESC
           ) AS active_rank
    FROM penalty
    WHERE is_active = true
)
UPDATE penalty AS p
SET is_active = false,
    updated_at = clock_timestamp()
FROM ranked_active_penalties AS ranked
WHERE p.penalty_id = ranked.penalty_id
  AND ranked.active_rank > 1;

CREATE UNIQUE INDEX IF NOT EXISTS ux_penalty_one_active_per_behavior
    ON penalty (behavior_id)
    WHERE is_active = true;

CREATE TABLE IF NOT EXISTS credibility_check_in (
    check_in_id uuid PRIMARY KEY DEFAULT uuidv7(),
    user_id uuid NOT NULL,
    check_in_date date NOT NULL,
    streak_days integer NOT NULL CHECK (streak_days > 0),
    reward_points integer NOT NULL DEFAULT 0 CHECK (reward_points BETWEEN 0 AND 10),
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    CONSTRAINT fk_credibility_check_in_user
        FOREIGN KEY (user_id) REFERENCES app_user(app_user_id) ON DELETE CASCADE
);

-- Keep databases that already ran an earlier version of this script compatible
-- with the 7-point base reward plus a maximum 3-point streak bonus.
ALTER TABLE credibility_check_in
    DROP CONSTRAINT IF EXISTS credibility_check_in_reward_points_check;
ALTER TABLE credibility_check_in
    DROP CONSTRAINT IF EXISTS ck_credibility_check_in_reward_points;
ALTER TABLE credibility_check_in
    ADD CONSTRAINT ck_credibility_check_in_reward_points
    CHECK (reward_points BETWEEN 0 AND 10);

CREATE UNIQUE INDEX IF NOT EXISTS ux_credibility_check_in_user_date
    ON credibility_check_in (user_id, check_in_date);

COMMIT;
