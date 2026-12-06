ALTER TABLE threads ADD COLUMN proposal bigint REFERENCES thesis_changes (id);

WITH pins AS (
    SELECT DISTINCT ON (t.id) t.id AS thread, tc.id AS proposal, tc.status, (a ->> 'assumption')::bigint AS assumption
    FROM threads t
    JOIN thread_events te ON te.thread = t.id
    JOIN thesis_changes tc ON tc.company = t.company
    CROSS JOIN LATERAL jsonb_array_elements(tc.edit -> 'assumptions') a
    CROSS JOIN LATERAL jsonb_array_elements(a -> 'events') e
    WHERE t.assumption IS NULL AND a ->> 'change' = 'add' AND e::bigint = te.event
    ORDER BY t.id, tc.id DESC
),
moved AS (
    SELECT thread, proposal, status, assumption, status = 'accepted' AND assumption IS NOT NULL AS to_assumption FROM pins
)
UPDATE threads t SET
    assumption = CASE WHEN m.to_assumption THEN m.assumption END,
    proposal = CASE WHEN m.to_assumption THEN NULL ELSE m.proposal END,
    closed_as = CASE WHEN m.status = 'rejected' AND t.closed_as IS NULL THEN 'noise' ELSE t.closed_as END,
    closed_at = CASE WHEN m.status = 'rejected' AND t.closed_as IS NULL THEN now() ELSE t.closed_at END
FROM moved m
WHERE m.thread = t.id;

DELETE FROM read_marks WHERE kind = 'thread' AND subject IN (SELECT id FROM threads WHERE assumption IS NULL AND proposal IS NULL);
DELETE FROM thread_events WHERE thread IN (SELECT id FROM threads WHERE assumption IS NULL AND proposal IS NULL);
DELETE FROM threads WHERE assumption IS NULL AND proposal IS NULL;

ALTER TABLE threads ADD CHECK (num_nonnulls(assumption, proposal) = 1);

CREATE INDEX threads_proposal ON threads (proposal) WHERE proposal IS NOT NULL;
