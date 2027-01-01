package health_test

import (
	"context"
	"errors"
	"log/slog"
	"net/http"
	"net/http/httptest"
	"testing"

	"connectrpc.com/connect"
	"connectrpc.com/grpchealth"
	"github.com/stretchr/testify/assert"
	"github.com/stretchr/testify/require"

	"github.com/ysomad/gigafrag/backend/internal/health"
)

const _service = "backend.v1.AccountService"

type fakePinger struct {
	err error
}

func (f fakePinger) Ping(context.Context) error {
	return f.err
}

func newChecker(databaseErr error) *health.Checker {
	return health.NewChecker(fakePinger{err: databaseErr}, slog.New(slog.DiscardHandler), _service)
}

func TestCheck(t *testing.T) {
	t.Parallel()

	tests := []struct {
		name        string
		service     string
		databaseErr error
		want        grpchealth.Status
	}{
		{name: "process, database reachable", service: "", want: grpchealth.StatusServing},
		{name: "service, database reachable", service: _service, want: grpchealth.StatusServing},
		{
			name:        "service, database down",
			service:     _service,
			databaseErr: errors.New("connection refused"),
			want:        grpchealth.StatusNotServing,
		},
	}

	for _, tt := range tests {
		t.Run(tt.name, func(t *testing.T) {
			t.Parallel()

			response, err := newChecker(tt.databaseErr).Check(t.Context(), &grpchealth.CheckRequest{Service: tt.service})
			require.NoError(t, err)
			assert.Equal(t, tt.want, response.Status)
		})
	}
}

func TestCheckUnknownService(t *testing.T) {
	t.Parallel()

	_, err := newChecker(nil).Check(t.Context(), &grpchealth.CheckRequest{Service: "backend.v1.NoSuchService"})
	assert.Equal(t, connect.CodeNotFound, connect.CodeOf(err))
}

func TestHTTP(t *testing.T) {
	t.Parallel()

	tests := []struct {
		name        string
		databaseErr error
		want        int
	}{
		{name: "database reachable", want: http.StatusOK},
		{name: "database down", databaseErr: errors.New("connection refused"), want: http.StatusServiceUnavailable},
	}

	for _, tt := range tests {
		t.Run(tt.name, func(t *testing.T) {
			t.Parallel()

			recorder := httptest.NewRecorder()
			newChecker(tt.databaseErr).ServeHTTP(recorder, httptest.NewRequestWithContext(t.Context(),
				http.MethodGet, health.Path, nil))
			assert.Equal(t, tt.want, recorder.Code)
		})
	}
}
