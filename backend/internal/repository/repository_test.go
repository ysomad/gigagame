//go:build integration

package repository_test

import (
	"os"
	"strings"
	"testing"
	"time"

	"github.com/jackc/pgx/v5/pgxpool"
	"github.com/stretchr/testify/require"

	"github.com/ysomad/gigagame/backend/internal/accounts"
	"github.com/ysomad/gigagame/backend/internal/repository"
)

// Runs against an empty database in TEST_DATABASE_URL (make test-integration); it migrates it and adds rows.
func TestAccounts(t *testing.T) {
	t.Parallel()

	url := os.Getenv("TEST_DATABASE_URL")
	if url == "" {
		t.Skip("TEST_DATABASE_URL is not set")
	}

	pool, err := pgxpool.New(t.Context(), url)
	require.NoError(t, err)
	t.Cleanup(pool.Close)

	require.NoError(t, repository.Migrate(t.Context(), pool))
	require.NoError(t, repository.Migrate(t.Context(), pool), "migrating again does nothing")

	store := repository.NewAccounts(pool)
	email := "player-" + strings.ReplaceAll(t.Name(), "/", "-") + "@example.com"

	createdAt := time.Date(2027, time.January, 1, 12, 0, 0, 0, time.UTC)

	account := accounts.NewAccount{ID: accounts.RandomID(), Email: email, PasswordHash: "hash", CreatedAt: createdAt}
	require.NoError(t, store.CreateAccount(t.Context(), account))

	taken := account
	taken.Email = "other-" + email
	require.ErrorIs(t, store.CreateAccount(t.Context(), taken), accounts.ErrIDTaken)

	sameEmail := account
	sameEmail.ID = accounts.RandomID()
	sameEmail.Email = strings.ToUpper(email)
	require.ErrorIs(t, store.CreateAccount(t.Context(), sameEmail), accounts.ErrEmailTaken,
		"emails are unique case-insensitively")
}
