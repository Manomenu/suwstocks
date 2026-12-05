CREATE TABLE journal (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    at timestamptz NOT NULL DEFAULT now(),
    actor text NOT NULL,
    action text NOT NULL,
    company text NOT NULL REFERENCES companies (ticker),
    subject_kind text,
    subject_id text,
    change text,
    reason text,
    CHECK ((subject_kind IS NULL) = (subject_id IS NULL))
);

CREATE INDEX journal_company ON journal (company, id DESC);
