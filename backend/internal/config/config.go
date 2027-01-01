// Package config reads settings from environment variables over the defaults in
// Default. A variable is named after its field in SCREAMING_SNAKE_CASE, such as
// DATABASE_URL for DatabaseURL; a field of a nested struct is prefixed with the struct
// name, such as HTTP_ADDR for HTTP.Addr. It only holds values; the packages that use
// them interpret them.
package config

import (
	"fmt"
	"log/slog"

	"github.com/caarlos0/env/v11"
)

type Config struct {
	// DatabaseURL is the PostgreSQL connection string, postgres://USER:PASSWORD@HOST:PORT/DB.
	DatabaseURL string
	Logger      Logger `envPrefix:"LOGGER_"`
	HTTP        HTTP   `envPrefix:"HTTP_"`
}

// Logger configures the JSON logs.
type Logger struct {
	// Level is debug, info, warn or error.
	Level     slog.Level
	AddSource bool
}

type HTTP struct {
	// Addr is the listen address, HOST:PORT; gRPC (h2c), gRPC-Web, Connect and health share it.
	Addr string
}

// Load returns Default with values set in the environment replacing it.
func Load() (Config, error) {
	cfg := Default()
	if err := env.ParseWithOptions(&cfg, env.Options{UseFieldNameByDefault: true}); err != nil {
		return Config{}, fmt.Errorf("load config: %w", err)
	}

	return cfg, nil
}
