CREATE TABLE IF NOT EXISTS replay_days (
    day date PRIMARY KEY,
    morning timestamptz NOT NULL,
    entered_at timestamptz NOT NULL
);
