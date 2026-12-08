ALTER TABLE companies
    ADD COLUMN research_budget text NOT NULL DEFAULT 'recommended' CHECK (research_budget IN ('light', 'recommended', 'extended')),
    ADD COLUMN daily_budget text NOT NULL DEFAULT 'recommended' CHECK (daily_budget IN ('light', 'recommended', 'extended'));

UPDATE research_runs SET failure = 'budget-spent' WHERE failure = 'turn-limit';
