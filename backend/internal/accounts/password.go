package accounts

import (
	"fmt"

	"github.com/alexedwards/argon2id"
)

// _passwordParams are the second recommended option of RFC 9106 (64 MiB, 3 passes). They are stored with every
// hash, so raising them later keeps old hashes valid.
var _passwordParams = &argon2id.Params{
	Memory:      64 * 1024, // KiB
	Iterations:  3,
	Parallelism: 4,
	SaltLength:  16,
	KeyLength:   32,
}

// HashPassword returns password hashed with argon2id and a random salt, in the PHC string format:
// $argon2id$v=19$m=65536,t=3,p=4$<salt>$<hash>.
func HashPassword(password string) (string, error) {
	hash, err := argon2id.CreateHash(password, _passwordParams)
	if err != nil {
		return "", fmt.Errorf("hash password: %w", err)
	}

	return hash, nil
}

// VerifyPassword tells whether password matches hash made by HashPassword, with the parameters stored in it.
func VerifyPassword(password, hash string) (bool, error) {
	// argon2 panics on an empty key, which the library passes through from a hash like "...$<salt>$".
	if _, _, key, err := argon2id.DecodeHash(hash); err == nil && len(key) == 0 {
		return false, fmt.Errorf("verify password: %w", argon2id.ErrInvalidHash)
	}

	match, err := argon2id.ComparePasswordAndHash(password, hash)
	if err != nil {
		return false, fmt.Errorf("verify password: %w", err)
	}

	return match, nil
}
