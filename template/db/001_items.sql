BEGIN;
CREATE TABLE items (
    id uuid PRIMARY KEY,
    name varchar(120) NOT NULL CHECK (length(btrim(name)) > 0)
);
COMMIT;
