// Backend serves accounts, unlocks, the server browser and match tickets. Composition root.
package main

import (
	"context"
	"log/slog"
	"net/http"
	"os"
	"os/signal"
	"syscall"
	"time"

	"connectrpc.com/connect"
	"connectrpc.com/grpchealth"
	"connectrpc.com/validate"
	"github.com/jackc/pgx/v5/pgxpool"

	"github.com/ysomad/gigagame/backend/internal/accounts"
	"github.com/ysomad/gigagame/backend/internal/config"
	"github.com/ysomad/gigagame/backend/internal/gen/proto/backend/v1/backendv1connect"
	"github.com/ysomad/gigagame/backend/internal/health"
	"github.com/ysomad/gigagame/backend/internal/repository"
)

const (
	shutdownTimeout   = 10 * time.Second
	readHeaderTimeout = 5 * time.Second
)

func main() {
	ctx, stop := signal.NotifyContext(context.Background(), os.Interrupt, syscall.SIGTERM)
	err := run(ctx)
	stop()

	if err != nil {
		slog.New(slog.NewJSONHandler(os.Stderr, nil)).ErrorContext(ctx, "backend stopped", slog.Any("error", err))
		os.Exit(1)
	}
}

func run(ctx context.Context) error {
	cfg, err := config.Load()
	if err != nil {
		return err
	}

	logger := slog.New(slog.NewJSONHandler(os.Stdout, &slog.HandlerOptions{
		Level:     cfg.Logger.Level,
		AddSource: cfg.Logger.AddSource,
	}))

	// Connects lazily; the migrations below need the database, then health reports it.
	pool, err := pgxpool.New(ctx, cfg.DatabaseURL)
	if err != nil {
		return err
	}
	defer pool.Close()

	if err := repository.Migrate(ctx, pool); err != nil {
		return err
	}

	checker := health.NewChecker(pool, logger, backendv1connect.AccountServiceName)
	accountService := accounts.NewService(repository.NewAccounts(pool), accounts.RandomID, time.Now, logger)
	// Every request is checked against the protovalidate rules of its message before the handler.
	validator := connect.WithInterceptors(validate.NewInterceptor())

	mux := http.NewServeMux()
	mux.Handle(grpchealth.NewHandler(checker))
	mux.Handle("GET "+health.Path, checker)
	mux.Handle(backendv1connect.NewAccountServiceHandler(accountService, validator))

	// gRPC needs HTTP/2; without TLS (dev, behind a TLS proxy) that is h2c.
	protocols := new(http.Protocols)
	protocols.SetHTTP1(true)
	protocols.SetUnencryptedHTTP2(true)

	server := &http.Server{
		Addr:              cfg.HTTP.Addr,
		Handler:           mux,
		Protocols:         protocols,
		ReadHeaderTimeout: readHeaderTimeout,
	}

	serveErr := make(chan error, 1)
	go func() {
		logger.InfoContext(ctx, "backend listening", slog.String("addr", cfg.HTTP.Addr))
		serveErr <- server.ListenAndServe()
	}()

	select {
	case err := <-serveErr:
		return err
	case <-ctx.Done():
	}

	// ctx is done by now; shutdown gets its own deadline.
	shutdownCtx, cancel := context.WithTimeout(context.WithoutCancel(ctx), shutdownTimeout)
	defer cancel()

	return server.Shutdown(shutdownCtx)
}
