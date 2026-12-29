# Milestone 3 — Movement (done 2026-12-25)

Quake-style movement (ground/air accel, air strafing, bunny hops, slopes, stairs) on Jolt, predicted and
corrected, at 100 ms / 2% loss. Left: live check with 2 windowed clients by hand.

```
PlayerInput -> PlayerMovement.Step(ref PlayerState, in PlayerInput, IPhysicsWorld)
               ground check -> friction -> accelerate (ground or air) -> gravity
               -> slide move (step up if blocked) -> snap
```

Rules that stay:
- **Jolt holds only static map geometry.** Everything that moves (players, hitboxes and their history,
  later thrown weapons, doors, platforms) lives in plain simulation code. Replays query a world that never
  changes; no Jolt body moves per tick. Every query shape is created at startup.
- Box hull, exact `AnalyticPhysicsWorld` (axis-aligned boxes, half-spaces) as tests' world and reference.
- Slide move: up to 4 casts, clip against each plane. Step up: try raised, cast down, keep the farther.
- A new press per jump. Wire velocity limit 64 m/s.
- Jolt ignores geometry a cast starts inside — now the `IPhysicsWorld` rule, so a stuck hull walks out.
  So a hull must never end inside: after snapping to the network grid `PlayerMovement` checks overlap and
  snaps back toward the tick's start (one overlap query per player tick).
- `collision_margin_fraction=0` in `project.godot`: Jolt otherwise rounds box edges.

Jolt from C# (arena, box hull, 20 000 calls):

| Query | µs/call | bytes/call |
|---|---|---|
| `DirectSpaceState.CastMotion` | 3.1 | 32 |
| `CastMotion` + `GetRestInfo` | 4.9 | 243 |
| `DirectSpaceState.IntersectRay` | 1.1 | 96 |
| `DirectSpaceState.IntersectShape` | 0.7 | 120 |
| `PhysicsServer3D.BodyTestMotion` (reused params) | 4.7 | 0 |
| `ShapeCast3D.ForceShapecastUpdate` | 3.8 | 0 |
| `RayCast3D.ForceRaycastUpdate` | 0.4 | 0 |

Decision: `GodotPhysicsWorld` uses `ShapeCast3D`/`RayCast3D` nodes (results stay in C++, 0 bytes), never
`DirectSpaceState` (new array/dictionary per call). `BodyTestMotion` depenetrates first, so it is not a pure
cast. Never call `GetCollider(i)` (managed wrapper) or pass a `Variant` per call; entity ids via
`Dictionary<Rid, int>`.

Physics check (now an engine test): 3852 hull casts, 2000 rays, 4000 overlaps agree with the analytic world
(worst 2.2 mm), 0 bytes; a 10 s bot run ends 0.5 mm apart. Release, 10 players: 45 µs per tick
(`ServerTickBenchmark`).

Open: capsule hull if edges feel sharp; Jolt float differences across OSes may cause small corrections
(check in M8).
