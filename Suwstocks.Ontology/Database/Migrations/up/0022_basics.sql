CREATE TABLE share_issuance_breakpoints (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    computed_on date NOT NULL UNIQUE,
    companies int NOT NULL CHECK (companies > 0),
    quantiles numeric[] NOT NULL CHECK (cardinality(quantiles) = 101)
);

CREATE TABLE basics_checks (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company text NOT NULL REFERENCES companies (ticker),
    checked_at timestamptz NOT NULL DEFAULT now(),
    filing text,
    form text,
    filed_on date,
    breakpoints bigint REFERENCES share_issuance_breakpoints (id),
    CHECK ((filing IS NULL) = (form IS NULL) AND (filing IS NULL) = (filed_on IS NULL))
);

CREATE INDEX basics_checks_company ON basics_checks (company, id DESC);

CREATE TABLE basics_answers (
    basics_check bigint NOT NULL REFERENCES basics_checks (id),
    rule text NOT NULL CHECK (rule IN ('share-issuance')),
    verdict text NOT NULL CHECK (verdict IN ('flag', 'no-flag', 'no-data')),
    gap text CHECK (gap IN ('filings-unavailable', 'no-figures', 'short-share-history', 'breakpoints-pending')),
    measured numeric,
    compared numeric,
    position int CHECK (position BETWEEN 0 AND 100),
    period_from date,
    period_to date,
    PRIMARY KEY (basics_check, rule),
    CHECK ((verdict = 'no-data') = (gap IS NOT NULL))
);

