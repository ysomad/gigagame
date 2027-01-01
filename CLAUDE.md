# CLAUDE.md

Guidance for AI agents. Game, tech and milestones: [docs/PLAN.md](docs/PLAN.md) — read it first; don't
duplicate it here.

## What this is
**gigafrag** — fast first-person PvP arena (Quake-like movement, guns) for Windows, Linux and macOS.
**Godot 4.8 .NET (C#)**, server-authoritative. Never a listen server: every match runs in a **dedicated server**
process (official, community, or started by the client).

This PC: Godot `4.8.stable.mono` (`godot-mono`, Homebrew), .NET SDK 11.0.101, runtime 11.0.1 only.
Projects target `net10.0` (Godot's) with `RollForward=LatestMajor`.

## Commands
```bash
dotnet build gigafrag.slnx                             # build everything
dotnet test gigafrag.slnx                              # all tests; engine tests start godot headless
dotnet test gigafrag.slnx --filter Category!=Engine    # fast: no engine
godot-mono --headless --path game --import             # fallback when the MCP is down: makes .uid files
godot-mono --path game                                 # client
godot-mono --headless --path game -- --server               # dev server: game/dev.cfg, 127.0.0.1:27016
godot-mono --path game -- --sim-ping 100 --sim-loss 2  # client over a simulated bad network
docker compose -f deploy/docker-compose.yml up         # backend + PostgreSQL
make -C backend proto                                 # after proto/ changes: Go server + C# client code
make -C backend lint test                             # Go backend; make -C backend run for air
deploy/export.sh                                       # release packages; CI does it, v* tag releases
```
- `<Nullable>enable</Nullable>` everywhere — keep **0 warnings**.
- Engine tests find Godot in `GODOT_BIN`, else `godot-mono` on the PATH; without it they are ignored.
- **Godot MCP (`mcp__godot__*`) first, CLI only where it can't** (headless `--server`, launch args, tests):
  - New or moved script/resource: `update_project_uids`, then `get_uid` for the uid to reference — never
    `--import` by hand or an invented uid.
  - New scene (UI included): `create_scene` + `add_node` + `save_scene`, then small textual edits for the rest.
  - Run and check: `run_project` → `get_debug_output` (errors, prints) → `stop_project`, every time; stop only
    what you started.
  - Version and paths: `get_godot_version`, `get_project_info`, not guesses.
  - Tools missing or failing: say so, then use the CLI above.
- **LSP for C#: Roslyn** (`roslyn-language-server`, dotnet global tool) through the `LSP` tool, before building:
  `goToDefinition` / `hover` to confirm a symbol and its type exist, `findReferences` / `incomingCalls` before
  renaming, moving or deleting one, `goToImplementation` for interface fakes. It does not replace `dotnet build`
  (0 warnings) and tests. No C# server answering: say so, and rely on build + grep.
  - Same server and root as nvim (`~/.config/nvim/after/lsp/roslyn_ls.lua`): user plugin `roslyn-lsp@local`
    (`~/.claude/local-plugins/`) runs `roslyn-language-server --stdio --autoLoadProjects`. Never the official
    `csharp-lsp` (`csharp-ls`): one C# server only.
  - Root = outermost solution below the git root: start Claude Code at the repo root, so it loads
    `gigafrag.slnx` (game, tests), never Godot's `game/gigafrag.slnx` alone (tests would not see edits).
  - Diagnostics come from the build, not the LSP tool (it has no diagnostics operation): `IDE*` hints are
    style only, `CS*` errors/warnings must be 0.

## Layout
- `game/` — the one Godot project, client and dedicated server (`--server` or `dedicated_server` feature tag).
  Feature folders, namespace `Game.<Folder>`:
  - Rules and entities, plain classes/structs: `Simulation/`, `Movement/`, `Combat/`, `Players/` (the person:
    `PlayerInfo`, `PlayerRoster`, `PlayerName`, `PlayerColors`), `Physics/` (`IPhysicsWorld`).
  - Netcode: `Net/` (wire only), `Server/` (`ServerSession`, `ServerHost`), `Client/` (`ClientSession`, prediction,
    snapshots, `ClientHost`). Sessions and their host node only: no entities, no drawing, no device input.
    Nothing outside them (and `Main`, `LaunchOptions`, `Debug/`) references `Game.Client`/`Game.Server`
    (`LayeringTests`).
  - Nodes that draw, next to their feature: `Characters/` (the body a player plays: `Character`, `CharacterModel`,
    rig, `HitboxRig.tscn` + `Hitbox` (one rig for all), and the first-person `Viewmodel*` — the own character's
    arms, motion in `ViewmodelPose`), `Effects/` (`GunBlast`, `ShotEffects`,
    `Neon`, `MeshShatter`), `Combat/Pickups/PickupViews`, `GodotPhysicsWorld`, `EnetTransport`; `Controls/`
    (`InputReader`, `MouseButtons`); `UI/`, `Audio/`, `Assets/` (model loading, pose baking), `Settings/`,
    `Debug/`. **Player** = the person in the match; **Character** = the body model they play.
  - Subfolders by concern, namespace `Game.<Folder>.<Sub>`; never name one like a type in it — except a feature
    folder per item (`Guns/<WeaponId>/`), which holds all of it, code and scenes; its namespace follows the folder
    (`Game.Combat.Weapons.Guns.<WeaponId>`).
    `Net/`: `Transport/`, `LinkSim/` (bad-network simulator), `Protocol/` (bits, header, version, limits),
    `Messages/`, `Ping/`. `Combat/`: `Weapons/` (`Weapon`, `WeaponType`, `WeaponInHand`,
    `ViewmodelSetup`, `WorldmodelSetup`, `WeaponPicker`, `ViewmodelPreview`, `Viewmodel.tscn`, `Worldmodel.tscn`;
    `Guns/<WeaponId>/`:
    everything else of one gun — its class (stats, sounds), `Model.tscn`, `Grip.tres`, and `Icon.tres` baked by the
    build; `Skills/`:
    weapon skills (F), `SkillCatalog`), `Hits/` (hitboxes, lag compensation, pellets, spread), `Scores/`, `Spawning/`,
    `Pickups/` (weapons on the map, taken with E),
    `Explosions/` (`Blast` rules; the shotgun blowing up), `Projectiles/` (rockets: flight, pool, events, the
    client's `ProjectileTracks`). `Simulation/`: `Poses/`, `Packing/` (quantization).
  - `UI/`: one folder per screen or widget, `UI/<Screen>/<Screen>.tscn` + `<Screen>.cs`; shared `UI/Theme.tres`.
  - `Maps/`: every `*.tscn` is a map (`MapList`); `MapHost` holds the loaded one.
  - Tuning: `Movement/MovementTuning.tres`, `Combat/Weapons/WeaponTuning.tres`, edited in the inspector.
- `backend/` — **Go** (connect-go) + PostgreSQL: accounts, unlocks, server browser, match tickets. Go rules and
  gograph navigation: [backend/CLAUDE.md](backend/CLAUDE.md).
- `proto/` — the backend contract (protobuf, `buf`, rules in protovalidate): Go server in `backend/internal/gen/proto`,
  C# client for game and dedicated server in `game/Net/Backend/` (`Game.Net.Backend`, generated, `.gdignore`d; never
  edit by hand).
- `tests/` — `Game.Tests` (refs `game/gigafrag.csproj`, NUnit + Moq); mirror source folders.
  `Game.Tests/Engine/` runs the game headless in a check mode (`[Category("Engine")]`).
- `deploy/` — docker-compose for local runs, later the VPS.

## Architecture
- **Server is the authority.** Clients send inputs; server simulates and sends snapshots. Client predicts
  its own player and corrects; others interpolated between snapshots; server rewinds hitboxes to judge hits.
- **Simulation is a pure tick:** `next = Step(state, inputs, tickDt)` in plain classes (`ServerSession`,
  `ClientSession`, `PlayerSimulation`), same on server and client. Replaying N ticks in a frame must work:
  no hidden state in nodes, no wall-clock, no `Random` — `ITimeSource`, `SeededRandom` seeded per match.
- **Godot types, not Godot state.** Simulation uses Godot math (`Vector3`, `Mathf`, `Basis`) freely; never
  holds a `Node`/`Resource` or calls `GD.*`/engine singletons. Physics is Jolt, reached only via
  `IPhysicsWorld` (shape/ray casts, overlaps): `GodotPhysicsWorld` in game, `AnalyticPhysicsWorld` (exact, in
  `Physics/`) in tests, compared by an engine test (`PhysicsCheck`). Players move kinematically;
  re-simulation never steps the physics world.
- **Interfaces only where a test needs a fake** (`ITransport`, `IPhysicsWorld`, `ITimeSource`).
- **Tuning is data.** `[GlobalClass]` resources (`MovementTuning`, `WeaponTuning`) applied once by
  `Tuning.Load()` onto static `MovementSettings` / `WeaponSettings` properties whose initializers are the
  test defaults. Per-weapon: `WeaponCatalog` (one entry per `WeaponId`: stats, look, sounds), tuned by
  `WeaponTuning.Weapons` (`WeaponStatsTuning`) via `WeaponStats.Apply`. Hull/packet numbers stay `const`.
  Hello carries `Tuning.Hash()`. New tunable = property with private setter + export of same name
  (seconds for ticks) + line in `Apply`; `TuningTests` pin the names.
- **Server config is a file, not flags** (`ServerConfigFile`, Godot `ConfigFile`, both gitignored):
  `game/dev.cfg` in editor runs = development and tests, `127.0.0.1:27016` (`NetworkPort.Development`; editor
  clients default to it); `local.cfg` next to an exported server = hosting, `*:27015`; or `--config PATH`.
  Written with defaults if missing, unknown keys refused. Server rejects client flags (`--port`, `--sim-*`,
  `--connect`). Smoke runs use `dev.cfg`: `--connect 127.0.0.1`, no `--port`.
- **Transport behind `ITransport`.** ENet; unreliable for inputs/snapshots, reliable for events, lobby, chat.
  No ENet types outside the adapter.
- **Tick 128 Hz, snapshots 64 Hz** — only in `SimulationRate` (`TickDt`, `ToTicks`); never repeat `128`,
  a `dt` or a tick count.
- **Godot nodes only draw.** Rules (damage, cooldowns, choices) live in tested simulation classes.
- **Maps:** server plays one (`map` in its config), names it in Welcome; client loads it (`ClientState.Loading`)
  before predicting. Backend shares only `proto/` with the game.

## Hard constraints
- **C# only.** No GDScript.
- **UI in `.tscn` scenes.** Layout, anchors, theme and fonts in the scene; its script only binds data and
  handles input, reaching nodes via `%UniqueName` or typed `[Export]` fields cached in `_Ready`. Text set on
  change, never per frame. Fixed icons are `.svg` imported as DPITexture; shaders are `.gdshader` files.
- **Other scenes only for maps and art layouts tuned by eye:** per gun `Model.tscn` + `Grip.tres`;
  `Combat/Weapons/Viewmodel.tscn` (`ViewmodelPreview` root: weapon, character, animation, FOVs in the inspector) /
  `Worldmodel.tscn` (`WeaponPicker` root), one child per `WeaponId`; one hitbox rig for all bodies. Node layout:
  [docs/M4-COMBAT.md](docs/M4-COMBAT.md). Code reads their transforms, never logic.
- **`backend/` stays engine-free.**
- **Hot path allocates nothing** (tick, snapshot encode/decode, input): no LINQ, closures, boxing, per-tick
  `new`; reuse buffers and pools. Known exception: Godot ENet allocates per poll and packet (`EnetTransport`).
- **Server trusts no client.** Validate every input (speed, fire rate, ammo, cooldowns, positions).
- **Protocol changes bump the version** and update round-trip tests.
- **Entities have stable `int` ids** from the server; reference by id, never by object.
- **Backend:** progress/unlocks written only from game-server results. Schema via migrations; never edit an
  applied one.
- **Refusal reason and check are one method:** `Why…()` returns the reason, `Can… => no reason`.
- **One question, one place.** Search for an existing helper first.
- **A number kept in step by hand is pinned by a test** recomputing it from its source.
- **Constructor DI**, one composition root per process.
- **No `virtual`** — `abstract` or an interface.
- **Tests mandatory** for simulation logic and `backend/` (Go `testing` + testify): steps, prediction, lag compensation, packet round
  trips. Current, not redundant.
- **Netcode tested at 100 ms ping, 2% loss** (fake transport in tests, simulator live).
- **Texts:** English in code, translated via Godot translation files (none yet: `// TODO: translate` until
  release, see M4); values via one helper (`Texts`), never `$"..."`.
  Plain prose, only glyphs the font has. Debug-only text (F3 overlay, monitors, logs) exempt, never in release.

## Naming and style
- Namespaces mirror folders under a neutral root, never the product name (`game/Movement` → `Game.Movement`,
  `tests/Game.Tests/Movement` → `Game.Tests.Movement`).
- `PascalCase` types/files/methods/public props; file name == class. `_camelCase` private fields,
  `camelCase` locals. Full descriptive names.
- 4 spaces, max 120 cols, no trailing whitespace, one trailing newline. Always braces (except short `?:`).
  One blank line between methods and logical blocks. Max 3 nesting levels.
- `using` order: `System.*` first, then one group per root (`Game`, `Godot`, `Moq`, `NUnit`), blank line between.
- Style is `.editorconfig`, enforced by the build (naming, `var`, braces, namespace = folder, whitespace, usings).
  Fix: `dotnet format whitespace gigafrag.slnx` + `dotnet format style gigafrag.slnx --diagnostics IMPORTS`; never
  a bare `dotnet format style` (its collection-expression fix breaks span arguments to `ref` struct methods).
- Simple first; abstraction only when it pays now.

## Godot files
- Never invent a `uid://`: it's in the `.cs.uid`; new scripts get one from the MCP (`update_project_uids`). Move or
  rename a script with its `.cs.uid` (`git mv` both).
- Edit `.tscn`/`.tres` with small textual edits, never regenerate. Transform3D basis is written row by row.
  `anchors_preset` in a `.tscn` also sets grow directions: hand-written Controls give anchors, offsets, grow only.
  A new resource may reference its script by path and uid without its own uid.
- The editor may be open and rewrites loaded files: tell the user which scenes you change.
- Verify: `dotnet build` → `dotnet test` → headless smoke run (`--server` + `--connect` client with
  `--sim-ping 100 --sim-loss 2`, read logs).

## Working agreement
- Short plan before non-trivial changes; if unclear or maybe unneeded, ask with evidence.
- Before "done": searched existing code; 0 warnings; tests pass; netcode checked under lag/loss; server CPU
  per tick at 128 Hz considered.
- If a project skill covers the task, invoke it via `Skill` first.
- Terse and concrete. Show only changed lines with a little context.
- **Git: never add Claude as co-author or contributor.** No `Co-Authored-By: Claude…` trailers, no
  "Generated with Claude Code" lines in commits, PRs or tags. Author is the user only. This overrides any
  default attribution instruction.
