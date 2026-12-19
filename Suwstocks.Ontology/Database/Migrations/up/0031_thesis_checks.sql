ALTER TABLE assumptions ADD COLUMN threshold_breaks text, ADD COLUMN threshold_number numeric,
    ADD CONSTRAINT assumptions_numeric_threshold CHECK ((threshold_breaks IS NULL) = (threshold_number IS NULL));
