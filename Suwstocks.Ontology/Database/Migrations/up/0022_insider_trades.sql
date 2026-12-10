CREATE TABLE insider_trades (
    event bigint PRIMARY KEY REFERENCES events (id),
    accession text NOT NULL,
    insider text NOT NULL,
    role text NOT NULL,
    officer_title text,
    direction text NOT NULL,
    shares numeric NOT NULL CHECK (shares > 0),
    price numeric CHECK (price > 0)
);

CREATE UNIQUE INDEX insider_trades_once ON insider_trades (accession, direction);
