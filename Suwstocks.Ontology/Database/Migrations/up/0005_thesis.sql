CREATE TABLE theses (
    company text PRIMARY KEY REFERENCES companies (ticker),
    sentence text,
    market_blind text,
    no_thesis text,
    CHECK ((sentence IS NULL) <> (no_thesis IS NULL)),
    CHECK (market_blind IS NULL OR sentence IS NOT NULL)
);

CREATE TABLE assumptions (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company text NOT NULL REFERENCES companies (ticker),
    position integer NOT NULL,
    kind text NOT NULL,
    claim text NOT NULL,
    indicator text,
    subject text,
    competitor text,
    period text,
    event_kind text,
    threshold text NOT NULL,
    horizon text NOT NULL,
    added_at timestamptz NOT NULL DEFAULT now(),
    removed_at timestamptz,
    CHECK ((indicator IS NULL) <> (event_kind IS NULL))
);

CREATE INDEX assumptions_current ON assumptions (company, position) WHERE removed_at IS NULL;

CREATE TABLE assumption_states (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    assumption bigint NOT NULL REFERENCES assumptions (id),
    state text NOT NULL,
    event bigint REFERENCES events (id),
    at timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX assumption_states_assumption ON assumption_states (assumption, id DESC);

CREATE TABLE thesis_changes (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company text NOT NULL REFERENCES companies (ticker),
    edit jsonb NOT NULL,
    status text NOT NULL,
    proposed_at timestamptz NOT NULL DEFAULT now(),
    decided_at timestamptz,
    CHECK ((status = 'waiting') = (decided_at IS NULL))
);

CREATE INDEX thesis_changes_company ON thesis_changes (company, id);
