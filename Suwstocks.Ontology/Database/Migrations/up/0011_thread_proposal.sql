ALTER TABLE threads ADD COLUMN proposal bigint REFERENCES thesis_changes (id);

UPDATE threads t SET proposal = (
    SELECT max(tc.id) FROM thesis_changes tc
    CROSS JOIN LATERAL jsonb_array_elements(tc.edit -> 'assumptions') a
    CROSS JOIN LATERAL jsonb_array_elements(a -> 'events') e
    JOIN thread_events te ON te.event = e::bigint AND te.thread = t.id
    WHERE tc.company = t.company
)
WHERE t.assumption IS NULL;

DELETE FROM read_marks WHERE kind = 'thread' AND subject IN (SELECT id FROM threads WHERE assumption IS NULL AND proposal IS NULL);
DELETE FROM thread_events WHERE thread IN (SELECT id FROM threads WHERE assumption IS NULL AND proposal IS NULL);
DELETE FROM threads WHERE assumption IS NULL AND proposal IS NULL;

ALTER TABLE threads ADD CHECK (num_nonnulls(assumption, proposal) = 1);

CREATE INDEX threads_proposal ON threads (proposal) WHERE proposal IS NOT NULL;
