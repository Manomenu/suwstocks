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
    rule text NOT NULL,
    verdict text NOT NULL CHECK (verdict IN ('fits', 'does-not-fit', 'flag', 'no-flag', 'no-data')),
    gap text,
    measured numeric,
    compared numeric,
    earlier numeric,
    earlier_on date,
    position int CHECK (position BETWEEN 0 AND 100),
    period_from text,
    period_to text,
    PRIMARY KEY (basics_check, rule),
    CHECK ((verdict = 'no-data') = (gap IS NOT NULL))
);

CREATE TABLE earnings_forecasts (
    company text NOT NULL REFERENCES companies (ticker),
    fiscal_year_end date NOT NULL,
    known_on date NOT NULL,
    eps numeric NOT NULL,
    PRIMARY KEY (company, fiscal_year_end, known_on)
);
