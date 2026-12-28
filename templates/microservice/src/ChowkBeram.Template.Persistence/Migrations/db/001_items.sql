CREATE TABLE items (
    id uuid PRIMARY KEY,
    created_utc timestamptz NOT NULL,
    name varchar(120) NOT NULL CHECK (length(btrim(name)) > 0)
);
