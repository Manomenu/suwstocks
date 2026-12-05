CREATE TABLE companies (
    ticker text PRIMARY KEY,
    name text NOT NULL,
    followed boolean NOT NULL DEFAULT false
);
