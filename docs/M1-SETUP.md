# Milestone 1 — Setup (done)

Empty working skeleton: 0-warning build, tests, Godot project as client or headless server, backend with
PostgreSQL in docker-compose.

Lasting facts:
- Godot 4.8 .NET targets `net10.0`; this PC has only .NET 11, so `Directory.Build.props` sets
  `RollForward=LatestMajor` (also `Nullable`, `TreatWarningsAsErrors`, `ImplicitUsings=disable`).
  Central package versions in `Directory.Packages.props`.
- Jolt is built into Godot: selected in project settings, no addon.
- Backend: minimal API, `GET /health` checks the database; connection string from config/env, `.env.example`
  in `deploy/`, real `.env` ignored. PostgreSQL `18.7-alpine` on `127.0.0.1:5433` (Podman works).
- `Game.Core` was later merged into the Godot project (one project, see CLAUDE.md).
