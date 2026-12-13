ALTER TABLE observation_sources ADD COLUMN evidence_kind text, ADD COLUMN evidence text,
    ADD CHECK ((evidence_kind IS NULL) = (evidence IS NULL)),
    ADD CHECK (evidence_kind IN ('quote', 'explanation'));

ALTER TABLE event_sources ADD COLUMN evidence_kind text, ADD COLUMN evidence text,
    ADD CHECK ((evidence_kind IS NULL) = (evidence IS NULL)),
    ADD CHECK (evidence_kind IN ('quote', 'explanation'));

ALTER TABLE promise_sources ADD COLUMN evidence_kind text, ADD COLUMN evidence text,
    ADD CHECK ((evidence_kind IS NULL) = (evidence IS NULL)),
    ADD CHECK (evidence_kind IN ('quote', 'explanation'));
