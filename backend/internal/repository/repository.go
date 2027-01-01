// Package repository owns the PostgreSQL database: migrations and the sqlc queries behind the services' stores.
package repository

import (
	"context"
	"errors"
	"fmt"

	"github.com/jackc/pgx/v5/pgconn"
	"github.com/jackc/pgx/v5/pgxpool"
	"github.com/jackc/pgx/v5/stdlib"
	"github.com/pressly/goose/v3"

	"github.com/ysomad/gigagame/backend/internal/accounts"
	"github.com/ysomad/gigagame/backend/internal/gen/sqlc"
	"github.com/ysomad/gigagame/backend/migrations"
)

const (
	_uniqueViolation  = "23505"
	_accountsIDKey    = "accounts_pkey"
	_accountsEmailKey = "accounts_email_key"
)

// Migrate applies the pending migrations.
func Migrate(ctx context.Context, pool *pgxpool.Pool) error {
	db := stdlib.OpenDBFromPool(pool)

	provider, err := goose.NewProvider(goose.DialectPostgres, db, migrations.FS)
	if err == nil {
		_, err = provider.Up(ctx)
	}

	if err := errors.Join(err, db.Close()); err != nil {
		return fmt.Errorf("migrate: %w", err)
	}

	return nil
}

// Accounts is the accounts.Store.
type Accounts struct {
	queries *sqlc.Queries
}

var _ accounts.Store = (*Accounts)(nil)

func NewAccounts(pool *pgxpool.Pool) *Accounts {
	return &Accounts{queries: sqlc.New(pool)}
}

func (a *Accounts) CreateAccount(ctx context.Context, account accounts.NewAccount) error {
	err := a.queries.CreateAccount(ctx, sqlc.CreateAccountParams{
		ID:           account.ID,
		Email:        account.Email,
		PasswordHash: account.PasswordHash,
		CreatedAt:    account.CreatedAt,
	})

	if pgErr, ok := errors.AsType[*pgconn.PgError](err); ok && pgErr.Code == _uniqueViolation {
		switch pgErr.ConstraintName {
		case _accountsIDKey:
			return accounts.ErrIDTaken
		case _accountsEmailKey:
			return accounts.ErrEmailTaken
		}
	}
	if err != nil {
		return fmt.Errorf("create account: %w", err)
	}

	return nil
}
