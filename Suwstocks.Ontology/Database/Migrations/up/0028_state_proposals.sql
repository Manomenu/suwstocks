ALTER TABLE threads DROP CONSTRAINT threads_check1;

ALTER TABLE threads ADD CONSTRAINT threads_pinned CHECK (assumption IS NOT NULL OR proposal IS NOT NULL);
