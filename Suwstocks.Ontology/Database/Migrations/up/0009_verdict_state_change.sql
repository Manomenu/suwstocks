ALTER TABLE verdicts
    ADD COLUMN state_change bigint REFERENCES assumption_states (id),
    ADD COLUMN state_before text,
    ADD CHECK ((state_change IS NULL) = (state_before IS NULL));
