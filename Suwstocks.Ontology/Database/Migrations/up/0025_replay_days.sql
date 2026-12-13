CREATE TABLE replay_days (
    day date PRIMARY KEY,
    morning timestamptz NOT NULL,
    entered_at timestamptz NOT NULL
);
