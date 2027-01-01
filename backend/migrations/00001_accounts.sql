-- +goose Up
-- No defaults: the backend sets every value, the random id included, so tests control them.
CREATE TABLE accounts (
    id            TEXT        PRIMARY KEY CHECK (id ~ '^[0-9]{17}$'),
    email         TEXT        NOT NULL,
    password_hash TEXT        NOT NULL,
    created_at    TIMESTAMPTZ NOT NULL,
    updated_at    TIMESTAMPTZ NULL
);

CREATE UNIQUE INDEX accounts_email_key ON accounts (lower(email));

-- +goose Down
DROP TABLE accounts;
