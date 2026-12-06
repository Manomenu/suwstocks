ALTER TABLE research_runs ADD COLUMN back_days integer CHECK (back_days > 0);
