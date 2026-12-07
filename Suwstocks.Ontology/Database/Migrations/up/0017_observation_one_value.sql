ALTER TABLE observations ADD CHECK (num_nonnulls(text, number, flag, stage) = 1);
