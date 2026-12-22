ALTER TABLE events ADD COLUMN merged_at timestamptz;

UPDATE events SET merged_at = recorded_at WHERE merged_into IS NOT NULL;

ALTER TABLE events ADD CHECK ((merged_into IS NULL) = (merged_at IS NULL));

ALTER TABLE event_sources ADD COLUMN added_at timestamptz NOT NULL DEFAULT now();

ALTER TABLE event_sources ADD COLUMN removed_at timestamptz;

UPDATE event_sources es SET added_at = e.recorded_at FROM events e WHERE e.id = es.event;

ALTER TABLE event_sources DROP CONSTRAINT event_sources_pkey;

CREATE UNIQUE INDEX event_sources_current ON event_sources (event, source) WHERE removed_at IS NULL;
