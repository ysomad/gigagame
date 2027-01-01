# syntax=docker/dockerfile:1
# Build context is backend/: generated code is committed, so the image needs no buf.

# 1. deps: modules only, cached until go.mod or go.sum change
FROM golang:1.27.5-alpine AS deps
WORKDIR /src
COPY go.mod go.sum ./
RUN --mount=type=cache,target=/go/pkg/mod go mod download

# 2. build: a static binary
FROM deps AS build
COPY . .
RUN --mount=type=cache,target=/go/pkg/mod --mount=type=cache,target=/root/.cache/go-build \
    CGO_ENABLED=0 go build -trimpath -ldflags="-s -w" -o /out/backend .

# 3. runtime: the binary alone, no shell, non-root
FROM gcr.io/distroless/static-debian12:nonroot
COPY --from=build /out/backend /backend
USER nonroot:nonroot
EXPOSE 8090
ENTRYPOINT ["/backend"]
