package accounts

import (
	"crypto/rand"
	"encoding/binary"
	"strconv"
)

// Account ids are random 17-digit numbers, like Steam ids in length, so they tell nothing about how many accounts
// exist.
const (
	_minID = 10_000_000_000_000_000 // the smallest 17-digit number
	_maxID = 99_999_999_999_999_999 // the largest
)

// RandomID returns a new account id in decimal. The remainder makes some ids 0.5% likelier than others, which does
// not matter for ids.
func RandomID() string {
	var b [8]byte
	_, _ = rand.Read(b[:]) // never fails
	return strconv.FormatUint(_minID+binary.LittleEndian.Uint64(b[:])%(_maxID-_minID+1), 10)
}
