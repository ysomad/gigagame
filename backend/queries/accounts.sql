-- name: CreateAccount :exec
INSERT INTO accounts (id, email, password_hash, created_at)
VALUES ($1, $2, $3, $4);
