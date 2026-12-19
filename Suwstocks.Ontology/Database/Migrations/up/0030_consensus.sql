CREATE TABLE consensus_copies (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company text NOT NULL REFERENCES companies (ticker),
    read_on date NOT NULL,
    url text NOT NULL UNIQUE,
    periods jsonb NOT NULL,
    kept_at timestamptz NOT NULL,
    UNIQUE (company, read_on)
);

ALTER TABLE sources ADD COLUMN consensus bigint REFERENCES consensus_copies (id);
