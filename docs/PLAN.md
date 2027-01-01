# gigagame — Plan

A fast first-person PvP arena with guns for PC.

## Game

- **Movement:** Quake-like: air strafing, bunny hopping, high speed. Walk, crouch, and an Apex-style slide on Shift.
- **Combat:** guns, starting with a pistol. Health only, seen only by its owner. Players collide. Melee (light swing, charged heavy, block, throw) was built in milestone 4 and removed on 2026-12-28 for simplicity; it comes back later.
- **Loadout:** pick melee before spawning. Guns on the map.
- **Modes:**
  - **FFA:** up to 10 players, respawns, frag or time limit.
  - **Teams:** 1v1 to 5v5, rounds, no respawn.
  - Match rules are set in the lobby.
- **Progression:** play to unlock weapons.

## Assets

Art style is undecided; default CC0 models for now.

- Models at real size (1 unit = 1 m), a player as big as the hull. Never scaled or stretched in code;
  a file with wrong units is fixed in its import settings. A model far off is warned about at load.
- Grey boxes and CC0 models, textures and sounds (Quaternius, OpenGameArt CC0).
- Players: the Quaternius animation mannequins (Universal Animation Library 1 and 2), male or female, picked
  on the connect screen and kept for the match (`BodyId`, sent in Hello and in every snapshot); one body color
  per player picked from the entity id. Both share one rig, mapped to Godot's humanoid profile at import
  (BoneMap), so every clip plays on both; each body has its own hitboxes. Clips beyond movement: jump take-off,
  air and landing, death, and getting up on respawn.

## Tech

- **Engine:** Godot 4.8 .NET, one project for client and dedicated server (selected with `--server` or the `dedicated_server` feature tag).
- **Code:** one Godot C# project. The simulation is plain classes and structs that use Godot math types but hold no nodes, so plain NUnit tests run it; Godot nodes run and draw it. Physics is Jolt, built into Godot since 4.4; the simulation reaches it only through its own `IPhysicsWorld` interface (shape casts, ray casts, overlaps). Players move kinematically with shape casts, so prediction can re-simulate ticks without stepping the physics world. Feel and balance numbers are resources edited in the inspector.
- **Maps:** every scene in `game/Maps/` is a map; the server plays one and tells joining clients which. For now only `Boxyard`. Picked in the lobby (milestone 5).
- **Netcode:** clients send inputs and the server simulates. Clients predict their own player and correct when the server disagrees. Other players are smoothed between snapshots. The server rewinds hitboxes to judge hits fairly under lag.
- **Tick:** always 128 Hz simulation, 64 Hz snapshots (every second tick). One constant in `SimulationRate`; client and server use the same.
- **Transport:** Godot ENet behind our own `ITransport` interface. Unreliable channel for inputs and snapshots, reliable channel for events. Can be swapped if garbage-collection hitches show up.
- **Packets:** custom bit-packing with quantization for inputs and snapshots; snapshots are full state (no deltas yet, fine at 10 players). A simple format for lobby and chat. Version check on connect.
- **Servers:** dedicated game servers only, never a listen server in the client: official (ours, the only ones that count for progress) and community (anyone with an account); maybe later a player hosts for friends by starting the dedicated server from the client. Clients find a server in the browser and connect to it.
- **Backend:** Go (connect-go, contract in `proto/`, code generated for the Go server and the C# client) + PostgreSQL:
  - Accounts: email + password (argon2id).
  - Unlock progress.
  - Server browser: servers register and send heartbeats.
  - Login gives a session token; the client trades it for a short, signed match ticket the game server checks
    offline. Design: [M6-BACKEND.md](M6-BACKEND.md).
- **Hosting:** docker-compose locally, one VPS later.
- **Platforms:** Windows, Linux and macOS. No Steam integration.

## Milestones

1. **Setup:** repo, Godot project, tests, docker-compose.
2. **Networked box:** headless server + 2 clients moving with prediction at 128 Hz. Test at 100 ms ping and 2% packet loss.
3. **Movement:** Quake-style movement on Jolt, predicted and corrected.
4. **Combat:** hitscan pistol, health, respawn, crouch and slide, lag compensation (melee removed, comes back later).
5. **Match loop:** match is Playing then Ended (no warmup), FFA and team rounds, lobby rules, scoreboard.
6. **Backend:** accounts, server browser, unlocks.
7. **Content:** maps, weapons, art pass, audio.
8. **Release prep:** builds for 3 platforms, VPS deploy, store.

## Risks

- **128 Hz load:** heavy for Godot. Profile server CPU (Jolt + rewinds) early and keep physics work per tick small.
- **Garbage collection:** Godot ENet allocates a new array per packet. Keep our hot path allocation-free and swap the transport if needed.
- **Engine ties:** Jolt lives inside Godot; the simulation sees it only through `IPhysicsWorld`. Fake it in tests; an engine test checks the real adapter matches the fake on the same shapes.

## Open

Art style, final asset source, unlock list, melee throw (postponed).

## To do

- **Directional legs:** strafing and running backwards reuse the forward run (played in reverse going
  back). Strafe and backward jog clips are in the paid Universal Animation Library Pro tier.
- **Remote attacks:** other players' shots show a tracer and sound (the `Attacked` event), but play no
  shoot clip on the body yet; the event is there to drive it.
