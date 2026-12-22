ALTER TABLE research_runs ADD COLUMN news integer NOT NULL DEFAULT 0 CHECK (news >= 0);

CREATE TABLE research_questions (
    run bigint NOT NULL REFERENCES research_runs (id),
    position integer NOT NULL CHECK (position >= 0),
    kind text NOT NULL,
    subject text,
    found boolean NOT NULL,
    answer text,
    PRIMARY KEY (run, position)
);
