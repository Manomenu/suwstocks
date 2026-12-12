CREATE TABLE factors (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name text NOT NULL
);

CREATE UNIQUE INDEX factors_once ON factors (lower(name));

INSERT INTO factors (name)
SELECT DISTINCT ON (lower(o.text)) o.text
FROM observations o JOIN slots s ON s.id = o.slot
WHERE s.indicator IN ('revenue-engine-depends-on', 'cost-line-depends-on') AND o.text IS NOT NULL
ORDER BY lower(o.text), o.id;

ALTER TABLE slots ALTER COLUMN company DROP NOT NULL;

ALTER TABLE slots ADD COLUMN factor bigint REFERENCES factors (id);

ALTER TABLE slots ADD CHECK ((company IS NULL) <> (factor IS NULL));

DROP INDEX slots_once;

CREATE UNIQUE INDEX slots_once ON slots (company, factor, indicator, lower(subject), competitor, period) NULLS NOT DISTINCT;

CREATE INDEX slots_factor ON slots (factor) WHERE factor IS NOT NULL;

CREATE TABLE promises (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company text REFERENCES companies (ticker),
    factor bigint REFERENCES factors (id),
    indicator text NOT NULL,
    subject text,
    period text,
    stage text,
    low numeric,
    high numeric,
    author_kind text NOT NULL,
    author text NOT NULL,
    words text NOT NULL,
    deadline date,
    recorded_at timestamptz NOT NULL DEFAULT now(),
    CHECK ((company IS NULL) <> (factor IS NULL)),
    CHECK ((stage IS NULL) = (low IS NOT NULL AND high IS NOT NULL)),
    CHECK (low <= high)
);

CREATE UNIQUE INDEX promises_once ON promises (
    company, factor, indicator, lower(subject), period, stage, low, high, deadline, author_kind, lower(author)
) NULLS NOT DISTINCT;

CREATE INDEX promises_company ON promises (company) WHERE company IS NOT NULL;

CREATE INDEX promises_factor ON promises (factor) WHERE factor IS NOT NULL;

CREATE TABLE promise_sources (
    promise bigint NOT NULL REFERENCES promises (id),
    source bigint NOT NULL REFERENCES sources (id),
    added_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (promise, source)
);
