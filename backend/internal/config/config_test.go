package config_test

import (
	"log/slog"
	"testing"

	"github.com/stretchr/testify/assert"
	"github.com/stretchr/testify/require"

	"github.com/ysomad/gigafrag/backend/internal/config"
)

func TestLoadDefaults(t *testing.T) {
	t.Parallel()

	cfg, err := config.Load()
	require.NoError(t, err)
	assert.Equal(t, config.Default(), cfg)
}

func TestLoadFromEnv(t *testing.T) {
	t.Setenv("DATABASE_URL", "postgres://u:p@db:5432/x")
	t.Setenv("LOGGER_LEVEL", "debug")
	t.Setenv("LOGGER_ADD_SOURCE", "true")
	t.Setenv("HTTP_ADDR", "127.0.0.1:9000")

	cfg, err := config.Load()
	require.NoError(t, err)
	assert.Equal(t, config.Config{
		DatabaseURL: "postgres://u:p@db:5432/x",
		Logger:      config.Logger{Level: slog.LevelDebug, AddSource: true},
		HTTP:        config.HTTP{Addr: "127.0.0.1:9000"},
	}, cfg)
}

func TestLoadPartialEnv(t *testing.T) {
	t.Setenv("HTTP_ADDR", ":9000")

	cfg, err := config.Load()
	require.NoError(t, err)

	want := config.Default()
	want.HTTP.Addr = ":9000"
	assert.Equal(t, want, cfg, "unset keeps the default")
}

func TestLoadInvalidEnv(t *testing.T) {
	for k, v := range map[string]string{
		"LOGGER_LEVEL":      "loud",
		"LOGGER_ADD_SOURCE": "maybe",
	} {
		t.Run(k, func(t *testing.T) {
			t.Setenv(k, v)

			_, err := config.Load()
			require.Error(t, err)
		})
	}
}
