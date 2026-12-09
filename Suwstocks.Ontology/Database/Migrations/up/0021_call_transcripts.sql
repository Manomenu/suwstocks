CREATE TABLE transcripts (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company text NOT NULL REFERENCES companies (ticker),
    quarter text NOT NULL,
    url text NOT NULL UNIQUE,
    kept_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (company, quarter)
);

CREATE TABLE transcript_statements (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    transcript bigint NOT NULL REFERENCES transcripts (id),
    number integer NOT NULL,
    speaker text NOT NULL,
    role text NOT NULL,
    words text NOT NULL,
    UNIQUE (transcript, number)
);

ALTER TABLE sources ADD COLUMN statement bigint REFERENCES transcript_statements (id);
