ALTER TABLE research_runs ADD COLUMN searches integer NOT NULL DEFAULT 0 CHECK (searches >= 0);
