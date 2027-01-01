-include .env
DOTENV = set -a; [ ! -f .env ] || . ./.env; set +a;

DB ?= $(or $(DATABASE_URL),postgres://gigafrag:gigafrag@localhost:5433/gigafrag)
ADDR ?= $(or $(HTTP_ADDR),127.0.0.1:8090)
TOOL = go tool
GOOSE = $(TOOL) goose -dir migrations postgres '$(DB)'
IMAGE ?= gigafrag-backend

.PHONY: proto sqlc generate build run test test-integration lint vuln sql migrate-up migrate-down migrate-status migrate-create docker clean

# proto lints ../proto and generates from it with buf (../buf.gen.yaml), all committed, CI checks it is current:
# Go messages and connect-go handlers in internal/gen/proto, the C# client in ../game/Net/Backend
proto:
	rm -rf internal/gen/proto
	find ../game/Net/Backend -name '*.cs' -delete
	cd .. && buf lint && buf generate

# sqlc generates typed Go for queries/ over the schema in migrations/ into internal/gen/sqlc, see sqlc.yaml
sqlc:
	$(TOOL) sqlc generate

# generate runs every code generator
generate: proto sqlc

build: generate
	go build -o bin/backend .

# run rebuilds and restarts on change (air, see .air.toml); listens on localhost so macOS does not ask to
# allow every new binary through the firewall
run:
	$(DOTENV) DATABASE_URL='$(DB)' HTTP_ADDR=$(ADDR) $(TOOL) air | hl -P --config=.hl.yaml

# vet runs in lint (golangci-lint govet)
test: generate
	go test -race -vet=off ./...

# test-integration runs the tests tagged integration against an empty database in TEST_DATABASE_URL, such as
# docker run --rm -p 127.0.0.1:55432:5432 -e POSTGRES_PASSWORD=test postgres:18.7-alpine
test-integration: generate
	go test -race -vet=off -tags=integration ./...

lint: vuln sql
	golangci-lint run ./...

# sql lints the migrations, see .sqruff
sql:
	@if ls migrations/*.sql >/dev/null 2>&1; then sqruff lint migrations; fi

vuln:
	$(TOOL) govulncheck ./...

migrate-up:
	$(GOOSE) up

migrate-down:
	$(GOOSE) down

migrate-status:
	$(GOOSE) status

# sequential numbers (00001_name.sql), Up and Down in one file
migrate-create:
	@test -n "$(name)" || (echo "usage: make migrate-create name=<name>" && exit 1)
	@mkdir -p migrations
	$(TOOL) goose -dir migrations -s create $(name) sql

docker:
	docker build -t $(IMAGE) .

clean:
	rm -rf bin
