CREATE TABLE verdicts (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    event bigint NOT NULL REFERENCES events (id),
    assumption bigint REFERENCES assumptions (id),
    verdict text NOT NULL,
    at timestamptz NOT NULL DEFAULT now(),
    replaced_at timestamptz
);

CREATE UNIQUE INDEX verdicts_current ON verdicts (event, assumption) NULLS NOT DISTINCT WHERE replaced_at IS NULL;

CREATE TABLE threads (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company text NOT NULL REFERENCES companies (ticker),
    assumption bigint REFERENCES assumptions (id),
    title text NOT NULL,
    opened_at timestamptz NOT NULL DEFAULT now(),
    closed_as text,
    closed_at timestamptz,
    CHECK ((closed_as IS NULL) = (closed_at IS NULL))
);

CREATE INDEX threads_company ON threads (company, id);

CREATE TABLE thread_events (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    thread bigint NOT NULL REFERENCES threads (id),
    event bigint NOT NULL REFERENCES events (id),
    summary text NOT NULL,
    added_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (thread, event)
);

CREATE TABLE read_marks (
    kind text NOT NULL,
    subject bigint NOT NULL,
    up_to bigint NOT NULL,
    PRIMARY KEY (kind, subject)
);
