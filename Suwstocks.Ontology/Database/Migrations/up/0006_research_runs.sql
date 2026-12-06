CREATE TABLE research_runs (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company text NOT NULL REFERENCES companies (ticker),
    ended_at timestamptz,
    failure text,
    facts integer NOT NULL DEFAULT 0 CHECK (facts >= 0),
    events integer NOT NULL DEFAULT 0 CHECK (events >= 0),
    documents integer NOT NULL DEFAULT 0 CHECK (documents >= 0),
    CHECK (ended_at IS NOT NULL OR failure IS NULL)
);

CREATE UNIQUE INDEX research_runs_one_running ON research_runs (company) WHERE ended_at IS NULL;

CREATE INDEX research_runs_company ON research_runs (company, id DESC);
