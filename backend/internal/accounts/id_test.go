package accounts_test

import (
	"strconv"
	"testing"

	"github.com/stretchr/testify/assert"
	"github.com/stretchr/testify/require"

	"github.com/ysomad/gigafrag/backend/internal/accounts"
)

func TestRandomID(t *testing.T) {
	t.Parallel()

	seen := make(map[string]bool, 1000)
	for range 1000 {
		id := accounts.RandomID()
		require.Len(t, id, 17)

		n, err := strconv.ParseUint(id, 10, 64)
		require.NoError(t, err)
		assert.GreaterOrEqual(t, n, uint64(10_000_000_000_000_000))
		assert.LessOrEqual(t, n, uint64(99_999_999_999_999_999))
		assert.False(t, seen[id], "repeated id %s", id)
		seen[id] = true
	}
}
