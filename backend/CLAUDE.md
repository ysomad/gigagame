# backend/ — Go

Accounts, unlocks, server browser, match tickets. Go + connect-go + PostgreSQL; engine-free, no game logic.
Root rules ([../CLAUDE.md](../CLAUDE.md)) still apply where they are not C#-specific.

## Commands
```bash
make proto                      # buf lint + generate: Go (internal/gen/proto) and the C# client (../game/Net/Backend)
make sqlc                       # queries/ over migrations/ → internal/gen/sqlc
make lint                       # govulncheck, sqruff (migrations, queries), golangci-lint (gofumpt, vet included)
make test                       # go test -race
make test-integration           # + tests tagged integration, against an empty DB in TEST_DATABASE_URL
make build                      # bin/backend
make run                        # air: rebuild and restart on change, 127.0.0.1:8090, logs through hl
make migrate-create name=<name> # migrations/0000N_<name>.sql, Up and Down in one file
make migrate-up | migrate-down | migrate-status
make docker                     # 3-stage image: deps, build, distroless runtime
```
`.env` in `backend/` (from `.env.example`) is loaded by make. Tools are pinned in `go.mod` (`go tool goose`, `sqlc`,
`air`, `govulncheck`, protoc plugins); `buf`, `golangci-lint`, `sqruff`, `hl` come from Homebrew.

## Layout
- `main.go` — the one command and composition root (constructor DI, no globals). Add `cmd/` only for a second
  binary.
- `internal/config/` — env-only settings over `Default()` (`caarlos0/env`, zero dependencies). Variable name =
  field name in SCREAMING_SNAKE_CASE, nested structs by `envPrefix` (`HTTP.Addr` → `HTTP_ADDR`); every setting
  optional. New setting = commented field + default in `defaults.go` + line in `.env.example` + `config_test.go`.
  It only holds values; the packages that use them interpret them.
- `internal/<feature>/` — one package per feature: the connect handler, its rules, and the small interface it needs
  (`accounts.Store`, `health.Pinger`). No database types in them. Health is `connectrpc.com/grpchealth` plus
  `GET /healthz` for probes.
- `internal/repository/` — owns PostgreSQL: runs the migrations on start (goose, embedded), implements the stores over
  sqlc; maps database errors to feature errors (`accounts.ErrEmailTaken`).
- `internal/gen/` — generated and committed, **never edited by hand**: `proto/` by buf, `sqlc/` by sqlc.
- `migrations/` — goose SQL, embedded (`migrations.FS`). `queries/` — sqlc queries.

## Contract (`../proto/backend/v1/`)
- The API is documented in the `.proto` files only, not here or in the README.
- Change the `.proto`, `make proto`, implement the handler. The C# client regenerates with it.
- connect-go runs with `simple`: handlers and clients take and return plain messages, no
  `connect.Request`/`connect.Response`; errors as `connect.NewError(code, err)`. Internal errors are logged and
  returned as `CodeInternal` without details.
- **Input rules live in the proto** (protovalidate, `buf.validate.field`), enforced by the `connectrpc.com/validate`
  interceptor before the handler, so invalid requests never reach it. Handlers check only what needs state.
- Wire compatibility: never reuse or renumber a field; old game clients must keep working (`buf breaking` in CI).
- One port: gRPC over h2c (the C# client), gRPC-Web, Connect JSON (curl), plain `GET /healthz` for probes.

## Rules
- Style: [CODE_STYLE.md](CODE_STYLE.md), formatted with gofumpt; `golangci-lint` 0 issues.
- JSON: `encoding/json/v2` (`json.MarshalWrite`, `json.UnmarshalRead`), never `encoding/json`. RPC messages go
  through connect-go, not hand-written JSON.
- **No database defaults**: the backend sets every value (timestamps from an injected `now func() time.Time`, never
  `time.Now()` inside a service), so tests control them. Ids too: a random 17-digit number as a string (proto, Go,
  `TEXT`), from an injected generator (`accounts.RandomID`), a collision retried; no identity or serial columns.
  `created_at NOT NULL`, `updated_at` nullable (set on change).
- Nullable columns map to the `database/sql` null types (`sql.NullTime`, `sql.NullString`, ...), never pointers
  (`sqlc.yaml` overrides).
- Migrations: goose, SQL only, created with `make migrate-create`; always Up and Down; never edit an applied one.
  Applied on start by `repository.Migrate`.
- Tests: standard `testing` with testify (`require` for preconditions, `assert` for checks), table-driven,
  `t.Parallel()`. Fakes are small hand-written structs behind the feature's interfaces. Handler tests go through the
  generated client, validation included, against an HTTP/2 `httptest` server. Repository tests are tagged
  `integration` and need a database.
- Passwords: argon2id only (`accounts.HashPassword` / `VerifyPassword`), parameters stored in the hash.
- Progress/unlocks written only from game-server results; game servers and clients have different credentials.

## Repository navigation (gograph)
The backend is indexed by `gograph` (MCP server `gograph` in `../.mcp.json`, rooted at `backend/`). **Don't use
`grep` or `cat` for structural Go analysis.**

1. Before architecture or code questions, use the `gograph_*` MCP tools (start with `gograph_capabilities`).
2. The server builds and refreshes its graph itself. If the tools are missing, run `gograph build .` in `backend/`,
   then CLI commands such as `gograph implementers <Interface>`, `gograph callers <symbol>`.
3. Before editing a symbol: `gograph_plan` with `with_context=true`. After editing: `gograph_review` with
   `uncommitted=true` (indexed blast radius and tests, not proof of behaviour).
4. To read one function, use the source tool instead of the whole file.
5. Text search only for string literals, config, generated code (`internal/gen/`), `.proto`, SQL and docs.
