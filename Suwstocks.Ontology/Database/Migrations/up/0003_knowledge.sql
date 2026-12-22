ALTER TABLE journal DROP COLUMN change;

CREATE TABLE sources (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    url text NOT NULL UNIQUE,
    kind text NOT NULL,
    title text NOT NULL,
    published_on date NOT NULL
);

CREATE TABLE slots (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company text NOT NULL REFERENCES companies (ticker),
    indicator text NOT NULL,
    subject text,
    competitor text REFERENCES companies (ticker),
    period text,
    CHECK (subject IS NULL OR competitor IS NULL)
);

CREATE UNIQUE INDEX slots_once ON slots (company, indicator, lower(subject), competitor, period) NULLS NOT DISTINCT;

CREATE INDEX slots_competitor ON slots (competitor) WHERE competitor IS NOT NULL;

CREATE TABLE observations (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    slot bigint NOT NULL REFERENCES slots (id),
    text text,
    number numeric,
    flag boolean,
    stage text,
    recorded_at timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX observations_slot ON observations (slot);

CREATE TABLE observation_sources (
    observation bigint NOT NULL REFERENCES observations (id),
    source bigint NOT NULL REFERENCES sources (id),
    added_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (observation, source)
);

CREATE TABLE events (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company text NOT NULL REFERENCES companies (ticker),
    kind text NOT NULL,
    title text NOT NULL,
    occurred_on date NOT NULL,
    recorded_at timestamptz NOT NULL DEFAULT now(),
    merged_into bigint REFERENCES events (id)
);

CREATE INDEX events_company ON events (company) WHERE merged_into IS NULL;

CREATE TABLE event_sources (
    event bigint NOT NULL REFERENCES events (id),
    source bigint NOT NULL REFERENCES sources (id),
    PRIMARY KEY (event, source)
);
