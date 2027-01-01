package config

import "log/slog"

// Default returns the settings used when the environment sets nothing: a local run against
// the compose database (deploy/docker-compose.yml) with the development password.
func Default() Config {
	return Config{ //nolint:gosec // G101: development password of deploy/docker-compose.yml, not a secret
		DatabaseURL: "postgres://gigagame:gigagame@localhost:5433/gigagame",
		Logger:      Logger{Level: slog.LevelInfo},
		HTTP:        HTTP{Addr: ":8090"},
	}
}
