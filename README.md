# gigafrag

Fast first-person PvP arena. Godot 4.8 .NET (C#), dedicated server, Go backend.
Design and milestones: [docs/PLAN.md](docs/PLAN.md). Rules for code: [CLAUDE.md](CLAUDE.md).

## Requirements

- Godot 4.8 .NET (`godot-mono`)
- .NET SDK 10 or newer
- Docker or Podman with compose (backend only)

## Layout

| Path | What |
|------|------|
| `game/` | Godot project: simulation, netcode, client and dedicated server, drawing, input. |
| `backend/` | Go (connect-go) + PostgreSQL. See `backend/CLAUDE.md`. |
| `proto/` | Backend contract (protobuf), documented in its `.proto` files. |
| `tests/` | `Game.Tests` (NUnit). |
| `deploy/` | docker-compose for local runs. |
| `docs/` | Plan and per-milestone notes. |

## Build and test

```bash
dotnet build gigafrag.slnx
dotnet test gigafrag.slnx
dotnet test tests/Game.Tests -c Release --filter Category=Benchmark        # server CPU per tick
godot-mono --headless --path game -- --physics-check                      # Jolt adapter vs exact world
```

## Run

Server and clients from a terminal:

```bash
godot-mono --headless --path game -- --server     # development server, game/dev.cfg (127.0.0.1:27016)
godot-mono --path game                            # client; hosts locally if no server is running
deploy/export.sh                                  # release packages in export/: Windows client, Windows + macOS servers
```

Local release (editor is always debug), exported into `export/run/`:

```bash
deploy/build-macos.sh [server|client]         # export both, or one
deploy/build-windows.sh                       # Windows client, zipped for friends: export/run/gigafrag-windows.zip
deploy/run-macos-server.sh                    # macOS server with game/local.cfg, keeps the Mac awake
deploy/run-macos-client.sh --connect 127.0.0.1 # macOS client, arguments go to the game
```

Hosting for friends: forward UDP 27015 to this Mac, run the server, friends `--connect` your public IP
with the same build. Behind a full-tunnel VPN set `address` in `local.cfg` to the Mac's LAN IP, so replies
leave past the VPN.

Releases: CI (`.github/workflows/build.yml`) tests, exports and smoke-tests every push; a `v*` tag
(`git tag v0.1.0 && git push origin v0.1.0`) publishes the packages as a GitHub release. The macOS app is
ad-hoc signed, not notarized: on first launch right-click it and choose Open, or run
`xattr -dr com.apple.quarantine gigafrag.app`.

The dedicated server reads a config file, both gitignored:
- `game/dev.cfg` in an editor run (development and tests): defaults to `127.0.0.1` port 27016, this machine only.
  Editor-run clients connect to 27016 unless given `--port`, so F5 and `--connect 127.0.0.1` find it.
- `local.cfg` next to the executable in an export (hosting): defaults to every address, port 27015.
  `deploy/run-macos-server.sh` runs the release server with `game/local.cfg`.
- Or the path given with `--config PATH`; a file named `dev.cfg` defaults to development, any other to hosting.

A missing file is written with its defaults and comments: `[server]` `port`, `address`, `map`;
`[network_simulation]` `ping_ms`, `jitter_ms`, `loss_percent`. The server takes no other option.

Client options (after `--`): `--connect HOST`, `--port N`, `--name NAME`, `--sim-ping MS`,
`--sim-jitter MS`, `--sim-loss PERCENT`. Example: `godot-mono --path game -- --sim-ping 100 --sim-loss 2`.
An exported client opens a connect screen (address, port, name); it remembers them in
`user://settings.cfg` with sensitivity, field of view and fullscreen. A lost connection returns there
with the reason.

From the editor: open `game/project.godot` and press F5. A run from the editor binary with no `--server`
or `--connect` also starts a server in the same process, unless one already listens on the port, in which
case it joins that one. So F5 alone is playable, and with Debug > Customize Run Instances set to 2 or more,
the first instance hosts and the others join. Exported games never host.

UI is built in code, so `Main.tscn` is an empty node. Maps are scenes in `game/Maps/`; open
`Boxyard.tscn` to see the grey-box arena that client and server load.

Controls: WASD move, space jump, Shift (pressed while moving, held) slide, C or Ctrl crouch, mouse look, left
mouse fire, right mouse (held) scope (on macOS, while Ctrl is held, any click fires), R reload, E pick up a weapon
(one of a slot you don't carry is taken on touch), Q strike, 1 and 2 or the wheel switch weapons, Esc opens the
settings menu.

Models are Quaternius packs (CC0) in `game/Models/Quaternius/`, named in `game/Assets/ModelPaths.cs`.
Sounds are `AudioStreamRandomizer` resources in `game/Audio/Sounds/` (named in `game/Audio/SoundPaths.cs`)
over recordings in `game/Audio/Recorded/` (sources and licences in its `License.txt`; the hit marker
and death voices are placeholders not cleared for release). A missing model draws a glowing box; a missing
sound plays nothing.

## Backend

```bash
cp deploy/.env.example deploy/.env    # set a password
docker compose -f deploy/docker-compose.yml up
curl localhost:8090/healthz
```

PostgreSQL 18.7 (alpine) listens on `127.0.0.1:5433`. To run the backend outside Docker against it, start
only the database with `docker compose -f deploy/docker-compose.yml up postgres`, then `go -C backend run .`.
The defaults expect `POSTGRES_PASSWORD=gigafrag` in `deploy/.env`; settings are env variables, listed in
`backend/.env.example`. Serves gRPC (h2c), gRPC-Web and Connect JSON on one port.

## TODO
- [x] эмоции (посмотреть какие есть дефолтные + тпоз)
- [ ] поправить визуально руки
- [ ] лучше иконка хедшота
- [ ] animations должны быть нативно через godot editor, щас немогу анимации просматривать
- [ ] play timer + gamemode (server config)
- [ ] shooting range
