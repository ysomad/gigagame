# CLAUDE.md

Guidance for AI agents. Game, tech and milestones: [docs/PLAN.md](docs/PLAN.md) — read it first; don't
duplicate it here.

## What this is
**gigagame** — fast first-person PvP arena (Quake-like movement, guns) for Windows, Linux and macOS.
**Godot 4.8 .NET (C#)**, server-authoritative. Players never host: every match runs on a **dedicated server**.

This PC: Godot `4.8.stable.mono` (`godot-mono`, Homebrew), .NET SDK 11.0.101, runtime 11.0.1 only.
Projects target `net10.0` (Godot's) with `RollForward=LatestMajor`.

## Commands
```bash
dotnet build gigagame.slnx                             # build everything
dotnet test gigagame.slnx                              # all tests; engine tests start godot headless
dotnet test gigagame.slnx --filter Category!=Engine    # fast: no engine
godot-mono --headless --path game --import             # after adding scripts/scenes: makes .uid files
godot-mono --path game                                 # client
godot-mono --headless --path game -- --server               # dedicated server, settings in game/dev.cfg
godot-mono --path game -- --sim-ping 100 --sim-loss 2  # client over a simulated bad network
docker compose -f deploy/docker-compose.yml up         # backend + PostgreSQL
deploy/export.sh                                       # release packages; CI does it, v* tag releases
```
- `<Nullable>enable</Nullable>` everywhere — keep **0 warnings**.
- Engine tests find Godot in `GODOT_BIN`, else `godot-mono` on the PATH; without it they are ignored.
- **Use the Godot MCP (`mcp__godot__*`) whenever it can do the job** — run/stop the project, read debug
  output, get or update uids, project info — instead of the CLI above. CLI only where it can't (headless
  `--server`, launch args, tests). Its scene tools obey *Hard constraints* (no UI scenes).

## Layout
- `game/` — the one Godot project, client and dedicated server (`--server` or `dedicated_server` feature tag).
  Feature folders, namespace `Game.<Folder>`:
  - Simulation and netcode, plain classes/structs: `Simulation/`, `Movement/`, `Combat/`, `Net/`,
    `Server/` (`ServerSession`), `Client/` (`ClientSession`), `Physics/` (`IPhysicsWorld`).
  - Nodes that run and draw it, next to them: `ServerHost`, `ClientHost`, `PlayerAvatar`, `Viewmodel`,
    `GodotPhysicsWorld`, `EnetTransport`; `UI/`, `Audio/`, `Assets/`, `Settings/`, `Debug/`.
  - Subfolders by concern, namespace `Game.<Folder>.<Sub>`; never name one like a type in it.
    `Net/`: `Transport/`, `LinkSim/` (bad-network simulator), `Protocol/` (bits, header, version, limits),
    `Messages/`, `Players/`. `Combat/`: `Weapons/` (`Guns/`: one class per gun with all of it — stats,
    model, sounds; its icon is baked from the model by the build; `Skills/`: weapon skills (F),
    `SkillCatalog`), `Hits/` (hitboxes, lag compensation, pellets, spread), `Scores/`, `Spawning/`,
    `Pickups/` (weapons on the map, taken with E),
    `Explosions/` (the shotgun blowing up). `Simulation/`: `Poses/`, `Packing/` (quantization).
    `Client/FirstPerson/` (viewmodel, `ViewmodelMotion` per family).
  - `Maps/`: every `*.tscn` is a map (`MapList`); `MapHost` holds the loaded one.
  - Tuning: `Movement/MovementTuning.tres`, `Combat/Weapons/WeaponTuning.tres`, edited in the inspector.
- `backend/` — ASP.NET Core + PostgreSQL: accounts, unlocks, server browser, match tickets.
- `tests/` — `Game.Tests` (refs `game/gigagame.csproj`), `Backend.Tests` (NUnit + Moq); mirror source folders.
  `Game.Tests/Engine/` runs the game headless in a check mode (`[Category("Engine")]`).
- `deploy/` — docker-compose for local runs, later the VPS.

## Architecture
- **Server is the authority.** Clients send inputs; server simulates and sends snapshots. Client predicts
  its own player and corrects; others interpolated between snapshots; server rewinds hitboxes to judge hits.
- **Simulation is a pure tick:** `next = Step(state, inputs, tickDt)` in plain classes (`ServerSession`,
  `ClientSession`, `PlayerSimulation`), same on server and client. Replaying N ticks in a frame must work:
  no hidden state in nodes, no wall-clock, no `Random` — `IClock` / `IRandom` seeded per match.
- **Godot types, not Godot state.** Simulation uses Godot math (`Vector3`, `Mathf`, `Basis`) freely; never
  holds a `Node`/`Resource` or calls `GD.*`/engine singletons. Physics is Jolt, reached only via
  `IPhysicsWorld` (shape/ray casts, overlaps): `GodotPhysicsWorld` in game, `AnalyticPhysicsWorld` in tests,
  compared by an engine test. Players move kinematically; re-simulation never steps the physics world.
- **Interfaces only where a test needs a fake** (`ITransport`, `IPhysicsWorld`, `ITimeSource`).
- **Tuning is data.** `[GlobalClass]` resources (`MovementTuning`, `WeaponTuning`) applied once by
  `Tuning.Load()` onto static `MovementSettings` / `WeaponSettings` properties whose initializers are the
  test defaults. Per-weapon: `WeaponCatalog` (one entry per `WeaponId`: stats, look, sounds), tuned by
  `WeaponTuning.Weapons` (`WeaponStatsTuning`) via `WeaponStats.Apply`. Hull/packet numbers stay `const`.
  Hello carries `Tuning.Hash()`. New tunable = property with private setter + export of same name
  (seconds for ticks) + line in `Apply`; `TuningTests` pin the names.
- **Server config is a file, not flags:** `dev.cfg` (`ServerConfigFile`, Godot `ConfigFile`) next to the
  executable, `game/dev.cfg` in editor runs (gitignored), or `--config PATH`; written with defaults if
  missing, unknown keys refused. Server rejects client flags (`--port`, `--sim-*`, `--connect`).
- **Transport behind `ITransport`.** ENet; unreliable for inputs/snapshots, reliable for events, lobby, chat.
  No ENet types outside the adapter.
- **Tick 128 Hz, snapshots 64 Hz** — only in `SimulationRate` (`TickDt`, `ToTicks`); never repeat `128`,
  a `dt` or a tick count.
- **Godot nodes only draw.** Rules (damage, cooldowns, choices) live in tested simulation classes.
- **Maps:** server plays one (`map` in `dev.cfg`), names it in Welcome; client loads it (`ClientState.Loading`)
  before predicting. Backend shares only protocol/contract types with the game.

## Hard constraints
- **C# only.** No GDScript.
- **No `.tscn` for UI** — build UI in code. Scenes only for maps plus art layouts tuned by eye: a scene per gun
  (`Assets/Weapons/*.tscn`: model, sight, muzzle and stock markers), a hold bench per gun
  (`Assets/Holds/<WeaponId>.tscn`, `HoldBench`/`WeaponHold`: `RightHand`/`LeftHand` markers shared by first person
  and other players, finger curl sliders per hand on its root (`FingerCurl`), `FirstPerson` eye at the hip with
  `Scoped`, `Side/Chest/Carry` for long guns; draws both views live), `Client/FirstPerson/Viewmodel.tscn`
  (`[Tool]` preview; shoulders and elbow poles for every gun), a hitbox
  rig per `BodyId` (`Assets/HitboxRigMale.tscn`, `HitboxRigFemale.tscn`, baked into its `PoseBank`). Editor
  previews: `GameLook`, `WorldFov`, `WeaponFov` (`ViewmodelPreview`). Code reads their transforms, never logic.
- **`backend/` stays engine-free.**
- **Hot path allocates nothing** (tick, snapshot encode/decode, input): no LINQ, closures, boxing, per-tick
  `new`; reuse buffers and pools.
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
- **Tests mandatory** for simulation logic and `backend/`: steps, prediction, lag compensation, packet round
  trips. Current, not redundant.
- **Netcode tested at 100 ms ping, 2% loss** (fake transport in tests, simulator live).
- **Texts:** English in code, translated via Godot translation files; values via one helper, never `$"..."`.
  Plain prose, only glyphs the font has. Debug-only text (F3 overlay, monitors, logs) exempt, never in release.

## Naming and style
- Namespaces mirror folders under a neutral root, never the product name (`game/Movement` → `Game.Movement`,
  `tests/Game.Tests/Movement` → `Game.Tests.Movement`).
- `PascalCase` types/files/methods/public props; file name == class. `_camelCase` private fields,
  `camelCase` locals. Full descriptive names.
- 4 spaces, max 120 cols, no trailing whitespace, one trailing newline. Always braces (except short `?:`).
  One blank line between methods and logical blocks. Max 3 nesting levels.
- `using` order: project → `System.*` → third-party (`Godot`, `Moq`, `NUnit`), aliases last.
- Simple first; abstraction only when it pays now.

## Godot files
- Never invent a `uid://`: it's in the `.cs.uid`; new scripts get one from the MCP or `--import`. Move or
  rename a script with its `.cs.uid` (`git mv` both).
- Edit `.tscn`/`.tres` with small textual edits, never regenerate. Transform3D basis is written row by row.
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
