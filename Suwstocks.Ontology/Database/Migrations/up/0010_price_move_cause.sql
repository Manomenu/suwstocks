ALTER TABLE events ADD COLUMN cause bigint REFERENCES events (id);

ALTER TABLE events ADD CHECK (cause IS NULL OR kind = 'price-move');
