package accounts_test

import (
	"context"
	"errors"
	"log/slog"
	"net/http"
	"net/http/httptest"
	"strings"
	"sync"
	"testing"
	"time"

	"connectrpc.com/connect"
	"connectrpc.com/validate"
	"github.com/stretchr/testify/assert"
	"github.com/stretchr/testify/require"

	"github.com/ysomad/gigafrag/backend/internal/accounts"
	backendv1 "github.com/ysomad/gigafrag/backend/internal/gen/proto/backend/v1"
	"github.com/ysomad/gigafrag/backend/internal/gen/proto/backend/v1/backendv1connect"
)

var _now = time.Date(2027, time.January, 1, 12, 0, 0, 0, time.UTC)

// fakeStore keeps accounts in memory by email; ids and emails are unique like in the database.
type fakeStore struct {
	mu       sync.Mutex
	accounts map[string]accounts.NewAccount
	err      error
}

func (f *fakeStore) CreateAccount(_ context.Context, account accounts.NewAccount) error {
	f.mu.Lock()
	defer f.mu.Unlock()

	if f.err != nil {
		return f.err
	}
	for _, stored := range f.accounts {
		if stored.ID == account.ID {
			return accounts.ErrIDTaken
		}
	}
	if _, ok := f.accounts[account.Email]; ok {
		return accounts.ErrEmailTaken
	}

	f.accounts[account.Email] = account

	return nil
}

const (
	_id1 = "10000000000000000"
	_id2 = "54213870965420431"
	_id3 = "99999999999999999"
)

// ids returns a newID that hands out ids in order, repeating the last one.
func ids(values ...string) func() string {
	var mu sync.Mutex

	return func() string {
		mu.Lock()
		defer mu.Unlock()

		id := values[0]
		if len(values) > 1 {
			values = values[1:]
		}

		return id
	}
}

// newClient serves the service as main.go does, validation included, over HTTP/2.
func newClient(t *testing.T, store *fakeStore, newID func() string) backendv1connect.AccountServiceClient {
	t.Helper()

	service := accounts.NewService(store, newID, func() time.Time { return _now }, slog.New(slog.DiscardHandler))
	mux := http.NewServeMux()
	mux.Handle(backendv1connect.NewAccountServiceHandler(service, connect.WithInterceptors(validate.NewInterceptor())))

	server := httptest.NewUnstartedServer(mux)
	server.EnableHTTP2 = true
	server.StartTLS()
	t.Cleanup(server.Close)

	return backendv1connect.NewAccountServiceClient(server.Client(), server.URL, connect.WithGRPC())
}

func newStore() *fakeStore {
	return &fakeStore{accounts: make(map[string]accounts.NewAccount)}
}

func TestCreateAccount(t *testing.T) {
	t.Parallel()

	store := newStore()
	client := newClient(t, store, ids(_id3))

	response, err := client.CreateAccount(t.Context(), &backendv1.CreateAccountRequest{
		Email:    "Player@Example.com",
		Password: "correct horse",
	})
	require.NoError(t, err)
	assert.Equal(t, _id3, response.GetAccountId())

	account, ok := store.accounts["player@example.com"]
	require.True(t, ok, "email stored in lower case")
	assert.Equal(t, _id3, account.ID)
	assert.Equal(t, _now, account.CreatedAt)

	matches, err := accounts.VerifyPassword("correct horse", account.PasswordHash)
	require.NoError(t, err)
	assert.True(t, matches, "password stored as its hash")
}

func TestCreateAccountEmailTaken(t *testing.T) {
	t.Parallel()

	client := newClient(t, newStore(), ids(_id1, _id2))

	_, err := client.CreateAccount(t.Context(), &backendv1.CreateAccountRequest{
		Email:    "player@example.com",
		Password: "correct horse",
	})
	require.NoError(t, err)

	_, err = client.CreateAccount(t.Context(), &backendv1.CreateAccountRequest{
		Email:    "PLAYER@example.com",
		Password: "another password",
	})
	assert.Equal(t, connect.CodeAlreadyExists, connect.CodeOf(err))
}

func TestCreateAccountInvalid(t *testing.T) {
	t.Parallel()

	tests := []struct {
		name     string
		email    string
		password string
	}{
		{name: "empty email", email: "", password: "correct horse"},
		{name: "not an email", email: "player", password: "correct horse"},
		{name: "email too long", email: strings.Repeat("a", 250) + "@x.io", password: "correct horse"},
		{name: "password too short", email: "player@example.com", password: "short"},
		{name: "password too long", email: "player@example.com", password: strings.Repeat("p", 129)},
	}

	for _, tt := range tests {
		t.Run(tt.name, func(t *testing.T) {
			t.Parallel()

			store := newStore()
			client := newClient(t, store, ids(_id1))

			_, err := client.CreateAccount(t.Context(), &backendv1.CreateAccountRequest{
				Email:    tt.email,
				Password: tt.password,
			})
			assert.Equal(t, connect.CodeInvalidArgument, connect.CodeOf(err))
			assert.Empty(t, store.accounts, "rejected before the handler")
		})
	}
}

func TestCreateAccountStoreFailureHidden(t *testing.T) {
	t.Parallel()

	store := newStore()
	store.err = errors.New("connection refused to 10.0.0.5")
	client := newClient(t, store, ids(_id1))

	_, err := client.CreateAccount(t.Context(), &backendv1.CreateAccountRequest{
		Email:    "player@example.com",
		Password: "correct horse",
	})
	assert.Equal(t, connect.CodeInternal, connect.CodeOf(err))
	assert.NotContains(t, err.Error(), "10.0.0.5")
}

func TestCreateAccountRetriesTakenID(t *testing.T) {
	t.Parallel()

	store := newStore()
	client := newClient(t, store, ids(_id1, _id1, _id2))

	_, err := client.CreateAccount(t.Context(), &backendv1.CreateAccountRequest{
		Email:    "first@example.com",
		Password: "correct horse",
	})
	require.NoError(t, err)

	response, err := client.CreateAccount(t.Context(), &backendv1.CreateAccountRequest{
		Email:    "second@example.com",
		Password: "correct horse",
	})
	require.NoError(t, err)
	assert.Equal(t, _id2, response.GetAccountId(), "next id after the taken one")
}

func TestCreateAccountGivesUpOnTakenIDs(t *testing.T) {
	t.Parallel()

	store := newStore()
	client := newClient(t, store, ids(_id1))

	_, err := client.CreateAccount(t.Context(), &backendv1.CreateAccountRequest{
		Email:    "first@example.com",
		Password: "correct horse",
	})
	require.NoError(t, err)

	_, err = client.CreateAccount(t.Context(), &backendv1.CreateAccountRequest{
		Email:    "second@example.com",
		Password: "correct horse",
	})
	assert.Equal(t, connect.CodeInternal, connect.CodeOf(err))
	assert.Len(t, store.accounts, 1)
}
