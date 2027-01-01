// Package accounts creates player accounts.
package accounts

import (
	"context"
	"errors"
	"log/slog"
	"strings"
	"time"

	"connectrpc.com/connect"

	backendv1 "github.com/ysomad/gigagame/backend/internal/gen/proto/backend/v1"
	"github.com/ysomad/gigagame/backend/internal/gen/proto/backend/v1/backendv1connect"
)

var (
	// ErrEmailTaken is returned by Store when an account with the email exists.
	ErrEmailTaken = errors.New("email taken")
	// ErrIDTaken is returned by Store when an account with the id exists.
	ErrIDTaken = errors.New("id taken")
)

// _idAttempts is how many random ids CreateAccount tries; a taken one is about accounts/(9*10^16) likely.
const _idAttempts = 3

// NewAccount is an account to store. The service sets every field.
type NewAccount struct {
	// ID from RandomID.
	ID string
	// Email in lower case.
	Email        string
	PasswordHash string
	CreatedAt    time.Time
}

// Store keeps accounts.
type Store interface {
	// CreateAccount stores an account, or returns ErrEmailTaken or ErrIDTaken.
	CreateAccount(ctx context.Context, account NewAccount) error
}

// Service answers AccountService. Requests reach it validated by their protovalidate rules.
type Service struct {
	store Store
	newID func() string
	now   func() time.Time
	log   *slog.Logger
}

var _ backendv1connect.AccountServiceHandler = (*Service)(nil)

// NewService creates accounts in store with ids from newID (RandomID outside tests), stamped by now
// (time.Now outside tests).
func NewService(store Store, newID func() string, now func() time.Time, log *slog.Logger) *Service {
	return &Service{store: store, newID: newID, now: now, log: log}
}

func (s *Service) CreateAccount(
	ctx context.Context,
	req *backendv1.CreateAccountRequest,
) (*backendv1.CreateAccountResponse, error) {
	hash, err := HashPassword(req.GetPassword())
	if err != nil {
		return nil, s.internal(ctx, err)
	}

	account := NewAccount{
		Email:        strings.ToLower(req.GetEmail()),
		PasswordHash: hash,
		CreatedAt:    s.now(),
	}

	for range _idAttempts {
		account.ID = s.newID()

		err = s.store.CreateAccount(ctx, account)
		if !errors.Is(err, ErrIDTaken) {
			break
		}
	}

	switch {
	case errors.Is(err, ErrEmailTaken):
		return nil, connect.NewError(connect.CodeAlreadyExists, err)
	case err != nil:
		return nil, s.internal(ctx, err)
	}

	return &backendv1.CreateAccountResponse{AccountId: account.ID}, nil
}

// internal logs err and returns an error that does not show it to the caller.
func (s *Service) internal(ctx context.Context, err error) error {
	s.log.ErrorContext(ctx, "create account", slog.Any("error", err))
	return connect.NewError(connect.CodeInternal, errors.New("internal error"))
}
