# Milestone 4 — Combat

Goal: playable FFA on LAN (macOS + Windows): pistol, health, death, respawn, players colliding, crouch and
slide, hits judged fairly under lag, at 100 ms ping and 2% loss.

Status (2026-12-29): built. Open: live check (Mac server, Mac + Windows clients, one at 100 ms / 2%,
10 minutes of duels, CPU per tick and GC logged). Melee (swing, charge, block) was built and removed
2026-12-28; it comes back later.

## Decisions

- **Lag compensation: client reports what it saw, server checks** (CS2, Valorant, Photon Fusion). Not a
  server-only estimate (a tick off under jitter) nor client-claimed hits (tolerance is free aim assist).
- **Player collision on.** Rewound positions are for hit tests only, never collision.
- **Health only**, no armor, sent only to its owner. No speedometer.
- **Placeholder art and audio: CC0.** Models from Quaternius (Universal Animation Library 2 mannequins,
  Ultimate Gun Pack); sounds recorded in `game/Audio/Recorded`.
- **First-person hands are the player model** (see Viewmodel). Weapons are separate models, never baked
  into arms. No legs in first person.
- **No translations for now.** Player-facing text is English in code, marked `// TODO: translate` — a
  temporary exception to CLAUDE.md, removed before release.
- **Walk and sprint:** `WalkSpeed` (320 ups) by default; hold Shift (`Sprint`) to run at `SprintSpeed`
  (480 ups) on the ground. Air strafing always uses `WalkSpeed`, so bunny hops feel the same.
- **Slide, Apex style:** only from a sprint — let go of Shift and press again within `SlideTapWindowTicks`
  (0.25 s). Speed boost at start, faster downhill, jump out keeping speed, gets under low obstacles.
  Movement only, no damage.
- **Crouch:** hold C or Ctrl to crouch-walk with the crouch hull (1.3 m); Crouch never slides. Only a slide
  gets under the 1 m fence; a slide ending where a crouch doesn't fit becomes `Crawling` (a 0.6 m crouch
  eye felt like lying on the floor).
- **Scope:** hold right mouse to raise the sights to the eye; view zooms by the weapon's scope zoom and mouse
  turning slows in step, in any stance. `PlayerState.Scoped` set by `PlayerCombat` (`WhyCannotScope`: dead,
  reloading), public in the snapshot. No slowdown or accuracy change. macOS turns Ctrl+click into right
  click and Ctrl crouches: while Ctrl is held any click fires and scope waits (`Client/MouseButtons`).
- **Weapon types:** `WeaponType` (Pistol) owns the hold, clips and first-person poses; `Weapon` (Pistol1)
  is only its scene (`Assets/Weapons/Pistol1.tscn`: model, `RearSight`, `FrontSight`, `Muzzle`). Scoped,
  code puts the sight line on the view axis (`Scoped` marker gives only its distance); kick goes straight
  back and pitches about the rear sight, so the sights stay centered.
- **Weapon catalog:** `Combat/WeaponCatalog` is the one place a weapon is defined. Per `WeaponId` (in
  `PlayerState.Weapon`, snapshots, combat events): `WeaponStats` (magazine, fire and reload time, range,
  scope zoom, damage per body part), family (`WeaponType`), scene, shot and reload sounds; tuned by a
  `WeaponStatsTuning` entry in `WeaponTuning.tres`. Parts: head, chest (incl. neck), hands, legs; damage is a
  number per part, no multiplier; only head shows the headshot marker. Each gun is a class in
  `Combat/Weapons/Guns/` holding all of it (stats, model, sounds); icons are baked from the models at build time.
- **Hitboxes follow the animation.** The body's clip is simulation: `PlayerAnimation` steps a `PlayerPose`
  in `PlayerState` after movement (clip, 16-bit phase, and during a 0.15 s blend the previous clip).
  Walking clips at stride speed, backwards when walking back, slide enter/exit, reload standing still.
  The pose is public in the snapshot, blended by `PlayerInterpolation`, rewound by `HitboxHistory`.
  Capsules placed by eye in `Assets/HitboxRigMale.tscn` / `HitboxRigFemale.tscn` (one bank per `BodyId`):
  a `BoneAttachment3D` per bone with a `Hitbox` (`CapsuleShape3D`, `Part` in the inspector). At start,
  server and client, `PoseBaker` plays the rig through every clip at 30 fps into a plain `PoseBank`
  (local bone transforms; strides for walking clips). `Hitboxes` poses a target from the bank (slerped
  frames, blends weighed like the mixer), tests a bounding box, then the ray against each capsule. The drawn
  body plays the same pose via an `AnimationTree` that only seeks (`CharacterModel.ShowPose`);
  `--pose-check` (engine test) holds them within 1 cm. Bank hash is in `Tuning.Hash`. Without model or rig,
  and in tests, `PoseBank.CreateDefault` is a still body from the hull, lowered per stance. F5 (debug) draws
  the capsules.
- **Hold and viewmodel layout are edited in the editor (2026-12-29: per gun).** Each gun has a hold bench
  (`Assets/Holds/<WeaponId>.tscn`, `HoldBench`): the gun at the origin, `RightHand`/`LeftHand` markers (hand bones in
  the gun's space) shared by the own arms and other players, `FirstPerson` (the eye at the hip, `Scoped` distance,
  preview camera), finger curl sliders per hand on the root (`HandCurl`, bent on top of the clip's fingers by
  `FingerCurl`), and beside it the character holding a copy as the game does (`Side/Chest/Carry`: a long gun's
  stock on the chest). Both views draw live while markers are dragged; the game reads the saved scene through
  `WeaponHold`. `Client/FirstPerson/Viewmodel.tscn` keeps what the body gives every gun: shoulders, elbow poles, a
  preview camera. Editor previews show imported materials (true 3D view); `GameLook` turns on the game's shader with
  `WorldFov`/`WeaponFov` for the exact frame through the preview camera. `--hold-check` (engine test) checks every
  bench and that the hands land on their markers. The IK elbow goes where the wrist stays straight and the forearm
  takes the hand's roll.
- Windows test builds are **release** exports (no debug overlay); the overlay is for macOS debug runs.

- **Weapons (2026-12-29):** the first of each kind in Quaternius's Ultimate Gun Pack (July 2019, its only
  version; launchers out, they need projectiles): Pistol1, Revolver1 (family Pistol), SubmachineGun1,
  AssaultRifle1, AssaultRifle2 (battle rifle), Bullpup1, Shotgun1, SniperRifle1 (family Rifle). The library has
  pistol clips only, so long guns play them too: one pose bank for all. `WeaponStats.Automatic` fires while held.
  Pellets: a fixed pattern (`PelletPattern`), no randomness; the server sums a victim's pellets into one hit.
- **Pickups, not switching:** everyone spawns with the pistol. Map markers `Pickup<WeaponId>[_x]` (`MapPickups`,
  read by server and client in name order); walking into one swaps the weapon in hand for it, full, and it comes
  back after `PickupRespawnTime` (20 s). Server only (`PickupRules`); the owner is corrected by the snapshot,
  which carries a bit per pickup (at most 32). Protocol 22.
- **Shotgun mishap (hidden):** the shotgun is overpowered (10 pellets × 35 chest / 70 head, 30 m; three chest
  pellets kill, scoped too) but from its third shot after a pickup (`MishapSafeShots` 2) any shot blows it up at
  `MishapChance` 0.3, rolled by the server on its own seeded draw. The holder dies (a self kill with the shotgun,
  attack Shot) and the pieces
  (`FragmentCount` 32, 6 m, 45 each) fly from the gun as rays against the rewound targets; anyone within
  `BlastRadius` (3 m) of the gun with no wall between dies outright. **No new networking:**
  piece directions hash the match seed, the holder's id and spawn serial (`GunExplosion.FragmentDirection`), all
  known to every client, so `Client/GunBlast` breaks the gun's own mesh (`MeshShatter`) into pieces that fly
  where the server's went; damage comes in the usual hit and kill events.
- **Fall damage:** a landing stopping more than `SafeFallSpeed` (22 m/s, about a 10 m drop) costs
  `FallDamagePerSpeed` (10) per m/s; below y −50 is death. Server only; a self kill without an attack (so it is
  never drawn as a blown-up gun). Boxyard spawns on its wall and pillar tops (8 m, safe) and one 24 m up: a
  straight drop kills, landing on Pillar1 below does not.

## Design

### Lag compensation

```
client: each input carries ViewDelay = input tick - render time of others (1/256-tick steps)
server: target time = input tick - ViewDelay, clamped to [now - MaxRewindTicks, now]; far from the
        server's own estimate -> use the estimate (now - RTT/2 - interpolation delay)
        lerp each target's history at that time (the client's interpolation function)
        ray vs map (Jolt) -> wall distance; ray vs rewound capsules -> nearest hit closer than the wall
```

- `HitboxHistory`: preallocated ring per player (position, stance, pose, life, spawn serial), written after
  each tick's movement; length from `LagCompensation.MaxRewindTicks` (200 ms).
- One interpolation function for drawing and rewind; a test pins it. Never lerp across a respawn.
- Shooter not rewound: the shot starts at their authoritative eye at that input's tick.
- Favors the shooter (hit up to ping + interpolation after reaching cover). If too much, cap full rewind
  above ~220 ms ping (Overwatch).

### Player collision

- `PlayerMovement` casts against the map and other players' hulls (axis-aligned boxes), taking the nearer.
- Server moves players in slot order. Client predicts against others' interpolated positions; bumps cause
  small corrections (tested at 100 ms / 2%).

### Crouch and slide

- Slide start: on the ground at `SlideStartSpeed` or more; hull drops to `SlideHullHeight`, friction drops,
  +`SlideBoost` along movement. Lasts while Shift is held and speed stays above the minimum; gains speed
  downhill, slows on flat or uphill.
- Cooldown: after a slide ends (slow, Shift released, airborne, jumped out) none starts for
  `SlideCooldownTicks` (`SlideReadyTick`); HUD bar above health refills meanwhile.
- Standing up needs the full hull to fit (one overlap query); otherwise stay crouched/crawling. Landing with
  Crouch held at slide speed starts a slide. A crouch jump lifts nothing (hull shrinks from the top).
- `Stance` (Standing, Sliding, Crouching, Crawling) is in the snapshot, so others see the low pose and hits
  use it. The eye for shots comes from `Stance`, not the camera.
- `IPhysicsWorld` has a low hull shape too, covered by the physics check.
- Starting values: crouch hull 1.3 m, eye 1.1 m; slide/crawl hull 0.8 m, eye 0.6 m; friction ×0.1; boost
  +5 m/s; cooldown 1 s; start ≥ 8 m/s; ends below 4 m/s; crouch speed 4 m/s.
- `Boxyard` (was DevArena) has a fence with a 1.0 m gap (slide only), a 1.35 m tunnel (crouch) and a long downhill.

### Combat state

- `PlayerState`: `Health`, `LifeState`, `RespawnTick`, `SpawnSerial`, `Weapon`, `Ammo`, cooldown ticks,
  `Scoped`, `Pose`. Snapshot to everyone: life, weapon, scope, reload timer, stance, pose. Owner only:
  health, ammo, cooldowns.
- `InputButtons`: Jump, Crouch, Fire, Reload, Scope, Sprint. Server checks fire rate, ammo, reload via
  `Why…()`/`Can…` (`FireRefusal`, `ReloadRefusal`, `ScopeRefusal`).
- Health 100, respawn 2 s. Pistol: semi-auto, magazine, reload, unlimited reserve; numbers in the catalog.
- Reliable events: hit (marker to shooter, direction to victim), kill (feed), spawn, attacked (others draw
  tracer and sound).
- Spawns: `Marker3D` named `Spawn*` in the map. Pick farthest from living enemies, ties by the match's
  `IRandom`, skip spawns blocked by a hull.

### Client

- Shooter's own effects at once (muzzle flash, tracer, sound); damage, markers, kills only from server events.
- Viewmodel: weapon plus own right arm, the mannequin cut at load to the arm's triangles, in the own color.
  Fixed shoulder, two-bone IK to the grip, fingers from the clip others see. Render layer 2, second camera
  in a transparent `SubViewport`, so it never sinks into walls. Recoil tween; a reload dips the pistol half
  out of view, bumps as the magazine goes in, racks on the way up. Others see the reload clip.
- Other players: same models in the interpolated `PlayerPose`.
- Dead: camera drops, "respawn in N" text.

### Assets

- `game/Models/<author>/<pack>/` with the pack's `License.txt`; only files in use.
- Each sound is an `AudioStreamRandomizer` `.tres` in `game/Audio/Sounds/` (variations, random pitch and
  volume). Paths only in `SoundPaths`. Buses Master / SFX / UI, each with a slider in the Esc menu.
- Models at real size, fixed in import settings, never scaled in code. Character faces +Z, turned 180°.
  Weapons point -Z, grip at origin; pistol 1.3× real length, revolver 1.6× (mannequin hands ~1.4× real), long
  guns real length except the sniper rifle at 1.25× (each gun's `root_scale` in its `.import`, as the pack's guns
  are not to one scale).
  Files, bones and clip names only in `ModelPaths`.

## Results (2026-12-25)

- 185 tests, 0 warnings. Physics check: both hulls agree with the exact world, 0 bytes.
- `ServerTickBenchmark`, 10 players running, crouching and firing at 100 ms / 2%: 65 µs per tick in Release,
  0 bytes.
- Headless smoke (server + 2 clients, one at 100 ms / 2%): 2 corrections at spawn, no errors; 1.5 to 3 ms
  per tick in debug with three Godot processes on one Mac (machine-bound, M2 commit measured the same).
- `deploy/export-clients.sh` builds Windows and macOS zips.

## Next: match loop (M5)

- `Match/MatchState`: `Playing` → `Ended`, no warmup. FFA: frag and time limit. Teams: rounds, no respawn.
- Rules from server args first (`--mode ffa --frag-limit 20 --time-limit 10`), lobby later.
- Scoreboard on Tab, names over players, results screen, then a new match.
