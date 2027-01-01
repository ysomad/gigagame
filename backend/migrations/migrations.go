// Package migrations holds the goose SQL migrations, applied on start by repository.Migrate.
package migrations

import "embed"

//go:embed *.sql
var FS embed.FS
