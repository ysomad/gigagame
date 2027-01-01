// Package health tells whether the backend can serve: the standard gRPC health service (grpc.health.v1, through
// connectrpc.com/grpchealth) for gRPC clients and probes, plain GET Path for docker and load balancers.
package health

import (
	"context"
	"encoding/json/v2"
	"fmt"
	"log/slog"
	"net/http"
	"slices"
	"time"

	"connectrpc.com/connect"
	"connectrpc.com/grpchealth"
)

// Path is the plain HTTP endpoint for docker and load balancer probes.
const Path = "/healthz"

const _pingTimeout = 2 * time.Second

// Pinger checks that the database answers.
type Pinger interface {
	Ping(ctx context.Context) error
}

// Checker reports the whole process ("") and each of its services as serving while the database answers.
type Checker struct {
	db       Pinger
	log      *slog.Logger
	services []string
}

var _ grpchealth.Checker = (*Checker)(nil)

// NewChecker checks db for the process and services, fully-qualified names such as
// backendv1connect.AccountServiceName.
func NewChecker(db Pinger, log *slog.Logger, services ...string) *Checker {
	return &Checker{db: db, log: log, services: services}
}

func (c *Checker) Check(ctx context.Context, req *grpchealth.CheckRequest) (*grpchealth.CheckResponse, error) {
	if req.Service != "" && !slices.Contains(c.services, req.Service) {
		return nil, connect.NewError(connect.CodeNotFound, fmt.Errorf("unknown service %q", req.Service))
	}

	status := grpchealth.StatusServing
	if !c.databaseReachable(ctx) {
		status = grpchealth.StatusNotServing
	}

	return &grpchealth.CheckResponse{Status: status}, nil
}

type httpResponse struct {
	Status   string `json:"status"`
	Database string `json:"database"`
}

// ServeHTTP answers GET Path: 200 when the database answers, 503 when not.
func (c *Checker) ServeHTTP(w http.ResponseWriter, r *http.Request) {
	status, body := http.StatusOK, httpResponse{Status: "ok", Database: "ok"}
	if !c.databaseReachable(r.Context()) {
		status, body = http.StatusServiceUnavailable, httpResponse{Status: "degraded", Database: "unreachable"}
	}

	w.Header().Set("Content-Type", "application/json")
	w.WriteHeader(status)
	if err := json.MarshalWrite(w, body); err != nil {
		c.log.DebugContext(r.Context(), "health response not written", slog.Any("error", err))
	}
}

func (c *Checker) databaseReachable(ctx context.Context) bool {
	ctx, cancel := context.WithTimeout(ctx, _pingTimeout)
	defer cancel()

	return c.db.Ping(ctx) == nil
}
