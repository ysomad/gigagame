package accounts_test

import (
	"strings"
	"testing"

	"github.com/stretchr/testify/assert"
	"github.com/stretchr/testify/require"

	"github.com/ysomad/gigagame/backend/internal/accounts"
)

func TestHashPasswordVerifies(t *testing.T) {
	t.Parallel()

	hash, err := accounts.HashPassword("correct horse")
	require.NoError(t, err)
	assert.True(t, strings.HasPrefix(hash, "$argon2id$v=19$m=65536,t=3,p=4$"), hash)

	ok, err := accounts.VerifyPassword("correct horse", hash)
	require.NoError(t, err)
	assert.True(t, ok)

	ok, err = accounts.VerifyPassword("wrong horse", hash)
	require.NoError(t, err)
	assert.False(t, ok)
}

func TestHashPasswordSaltsEachHash(t *testing.T) {
	t.Parallel()

	first, err := accounts.HashPassword("same password")
	require.NoError(t, err)

	second, err := accounts.HashPassword("same password")
	require.NoError(t, err)
	assert.NotEqual(t, first, second)
}

func TestVerifyPasswordMalformed(t *testing.T) {
	t.Parallel()

	for _, hash := range []string{
		"",
		"plain",
		"$bcrypt$v=19$m=65536,t=3,p=4$c2FsdA$aGFzaA",
		"$argon2id$v=18$m=65536,t=3,p=4$c2FsdA$aGFzaA",
		"$argon2id$v=19$m=x,t=3,p=4$c2FsdA$aGFzaA",
		"$argon2id$v=19$m=65536,t=3,p=4$!!$aGFzaA",
		"$argon2id$v=19$m=65536,t=3,p=4$c2FsdA$",
	} {
		t.Run(hash, func(t *testing.T) {
			t.Parallel()

			_, err := accounts.VerifyPassword("password", hash)
			require.Error(t, err)
		})
	}
}
