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
  click and Ctrl crouches: while Ctrl is held any click fires and scope waits (`Controls/MouseButtons`).
- **Weapon types:** `WeaponType` (Pistol) owns the hold, clips and first-person poses; `Weapon` (Pistol1)
  is only its scene (`Combat/Weapons/Guns/Pistol1/Model.tscn`: model, `RearSight`, `FrontSight`, `Muzzle`). Scoped,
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
  Capsules placed by eye in `Characters/HitboxRig.tscn` on the male character (`ModelPaths.HitboxBody`): **one rig and
  one bank for every `BodyId` (2026-12-31)**, so all characters are hit alike and walk at the same rate; the female
  body is drawn a few cm off them. A `BoneAttachment3D` per bone with a `Hitbox` (`CapsuleShape3D`, `Part` in the
  inspector). At start, server and client, `PoseBaker` plays the rig through every clip at 30 fps into a plain
  `PoseBank`
  (local bone transforms; strides for walking clips). `Hitboxes` poses a target from the bank (slerped
  frames, blends weighed like the mixer), tests a bounding box, then the ray against each capsule. The drawn
  body plays the same pose via an `AnimationTree` that only seeks (`CharacterModel.ShowPose`);
  `--pose-check` (engine test) holds the rig's body within 1 cm. Without model or rig,
  and in tests, `PoseBank.CreateDefault` is a still body from the hull, lowered per stance. F5 (debug) draws
  the capsules.
- **Gun layout: every place a node, tuned by eye (current state, 2026-12-30).** Per gun in
  `Combat/Weapons/Guns/<WeaponId>/`: class (stats, sounds), `Model.tscn` (model, `RearSight`, `FrontSight`,
  `Muzzle`, stock), `Grip.tres` (finger bone rotations keyed in the skeleton editor: animations `grip` and
  `third_person_grip`) and the baked `Icon.tres`. All guns share two scenes, each a root with one child
  per `WeaponId` (`Weapon` picks the one shown in the editor, only it draws a preview; the game takes its gun's child
  with `WeaponPicker.Take`):
  - `Combat/Weapons/Viewmodel.tscn`, root `ViewmodelPreview` (2026-12-31): the one first-person preview. Inspector:
    `Weapon`, `Character` (whose arms), `Animation` (Hold, Walk, Fire, Reload, Draw, Scope), `Phase`/`Playing`,
    `GameLook`, `WorldFov`, `WeaponFov`; one saved `Camera` kept at the picked gun's eye. `Hold` shows the saved nodes
    to drag; other animations play a copy of them through `ViewmodelPose` (the game's motion, tested), rebuilt when a
    node changes. The game's shader comes off on save. Children `ViewmodelSetup` (data only): `RightHand`/`LeftHand`
    (wrist bones in the gun's space) and `FirstPerson` = the eye at the hip with `Aim` (scoped distance),
    `RightShoulder`, `LeftShoulder`,
    `RightElbow`, `LeftElbow`.
  - `Combat/Weapons/Worldmodel.tscn`, root `WeaponPicker`, children `WorldmodelSetup`: `Chest/Gun` (the gun in the
    character's axes, on an anchor kept at the upper chest bone by `ChestAnchor`, so it follows crouch and run yet
    points ahead whatever the
    clip twists the torso to), `RightHand`/`LeftHand` under it, `RightElbow`/`LeftElbow` poles, a `HandPose` with
    `root_node = ../..` keyed on the root's shared male `Character` (`ShowGrip` off while keying). Previews any
    `PoseClip` at a phase or playing, either body, any gun held through `WeaponInHand`.

  Arms use Godot's `TwoBoneIK3D` (pole = elbow node) + `CopyTransformModifier3D` (hand turn) aimed at the nodes
  (`ArmRig`), fingers by `HandPoseModifier`; all run in the editor, so dragging a node moves the view live through the
  game's own code (`ViewmodelArms`, `ArmRig`, `ChestAnchor`). A shoulder slides straight ahead when its hand is out of
  reach (scoped, long guns), but never into view at the weapon FOV: past the screen's bottom edge it goes down along it
  instead, so the arm always runs off the screen (`ViewmodelArms.KeepCutOutOfView`). Long guns sit with the stock in
  the right shoulder, the support hand as far forward as the arm reaches; pistols in both hands. A view without a
  `LeftHand` leaves the left arm on the clip. The support hand holds a long gun as in Counter-Strike: palm up under the
  handguard, knuckles just right of its underside, fingers curled up the right side, thumb along the left.
  `ForearmRoll` turns the forearm about its length to the hand's twist, so a wrist only bends; the first-person right
  shoulder sits high and behind the eye so the forearm runs into the grip, not up from below. Editor previews show
  imported materials; the viewmodel's `GameLook` turns on the game's shader with `WorldFov`/`WeaponFov`.
  `--weapon-setup-check` (engine test): every viewmodel and worldmodel has its nodes and grips, hands within 1 cm in
  both, the gun at real size in both.
- Windows test builds are **release** exports (no debug overlay); the overlay is for macOS debug runs.

- **Weapons (2026-12-29):** the first of each kind in Quaternius's Ultimate Gun Pack (July 2019, its only
  version; launchers out, a rocket launcher of plain shapes stands in, see Projectiles): Pistol1, Revolver1 (family
  Pistol), AssaultRifle1, AssaultRifle2 (battle rifle), Bullpup1, Shotgun1, SniperRifle1 (family Rifle);
  SubmachineGun1 dropped 2026-12-30, too like the bullpup; Bullpup1 draws `SubmachineGun_2.fbx` since 2027-01-01.
  The library has pistol clips only, so long guns play them too: one pose bank for all.
  `WeaponStats.Automatic` fires while held.
  Pellets: a fixed pattern (`PelletPattern`), no randomness; the server sums a victim's pellets into one hit.
- **Pickups, not switching:** everyone spawns with the pistol. Map markers `Pickup<WeaponId>[_x]` (`MapPickups`,
  read by server and client in name order); walking into one whose slot is free takes it in hand, full, the weapon
  held going to the holster (2026-12-31; before, it went to the holster); one of a taken slot waits for the use key,
  which swaps it for the weapon of its slot. It comes back after `PickupRespawnTime` (20 s). Server only
  (`PickupRules`); the owner is corrected by the snapshot, which carries a bit per pickup (at most 32). Protocol 22.
- **Shotgun mishap (hidden):** the shotgun is overpowered (10 pellets × 35 chest / 70 head, 30 m; three chest
  pellets kill, scoped too) but from its third shot after a pickup (`MishapSafeShots` 2) any shot blows it up at
  `MishapChance` 0.3, rolled by the server on its own seeded draw. The holder dies (a self kill with the shotgun,
  attack Shot) and the pieces
  (`FragmentCount` 32, 6 m, 45 each) fly from the gun as rays against the rewound targets; anyone within
  `BlastRadius` (3 m) of the gun with no wall between dies outright. **No new networking:**
  piece directions hash the match seed, the holder's id and spawn serial (`GunExplosion.FragmentDirection`), all
  known to every client, so `Effects/GunBlast` breaks the gun's own mesh (`MeshShatter`) into pieces that fly
  where the server's went; damage comes in the usual hit and kill events.
- **Projectiles (2026-12-31): rocket launcher, Quake style.** `RocketLauncher1` fires slow rockets
  (`ProjectileStats` in `WeaponStats`: 28 m/s, 100 direct, 100 splash over 3.75 m falling off in a straight line,
  half the splash and the full push to oneself, 16 m/s push at the middle). Server only (`Combat/Projectiles/`,
  `ServerSession.StepProjectiles`); a rocket flies straight, so its position is a function of time, and it is
  swept every tick (one ray against the map, body boxes grown by its radius; never its owner) against the bodies
  as they are now, not rewound. Splash: `Explosions/Blast` (also the shotgun's), a wall between shields; the push
  is the rocket jump. Hurt is a `Blast` attack, credited to the shooter for the weapon that fired, wherever they are.
  - **Lag (A2, Quake Live's "lag haxx"):** a new rocket is flown ahead at once by the shooter's `ViewDelay`, capped
    at `ProjectileCatchUp` (0.1 s), so it meets the bodies as they are now where the shooter saw it meet them on
    screen; a shooter lagging more leads the rest. Not A1 (aim by ping) nor per-tick rewind (unfair to dodgers).
  - **Network:** no snapshot data. Reliable `ProjectileMessage`: `Launched` (origin, yaw, pitch, fire tick,
    catch-up: all its flight follows from), `Exploded` (id, where), `Vanished` (its shooter left). Joining
    players get those in flight after Welcome. Protocol 30.
  - **Client:** every rocket is drawn at the time the other players are drawn at (`OthersDrawTime`), so on screen it
    meets them where the server's met them. The own one starts from the own prediction at once and the server's
    launch takes its place by fire tick (`ProjectileTracks`); it stops hidden at the map until the server says where
    it exploded, and bursts when it gets there (`GunBlast.Flash`, the gun explosion's sound).
  - **Own knockback (B1):** not predicted; the push reaches the shooter in the next snapshot and replays as any
    correction, a round trip late, as in Quake 3 and TF2. Predicting it against the map (B2) is the next step if
    playtests want it. Standing still, a rocket at the feet throws the shooter 1.5 m up for 35 damage.
  - Placeholder model of plain shapes, the shotgun's hand layout and grip, and the shotgun's recordings pitched
    down; Boxyard has one under its central deck. 10 players on rockets: 30 us a tick in Release, 0 bytes.
- **Fall damage:** a landing stopping more than `SafeFallSpeed` (22 m/s, about a 10 m drop) costs
  `FallDamagePerSpeed` (10) per m/s; below y −50 is death. Server only; a self kill without an attack (so it is
  never drawn as a blown-up gun). An 8 m drop (the outer walls) is safe; 16 m hurts without killing.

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
- `Boxyard` (rebuilt 2027-01-01, the only map; generated, every piece mirrored through the center): an 80 m yard
  with 8 m walls; in the middle a 16 x 16 m deck at 4 m on four pillars, open below, with waist-high parapets, two
  ramps and two 0.5 m-step stairs up, and two catwalks out to 8 m towers that have their own ramps down. Crates (1.5 m
  ones climb with a jump), low walls, L walls and columns for cover. 18 spawns in mirrored pairs (ground, under the
  catwalks, tower tops). Pickups: rocket launcher under the deck and sniper rifle on it, once each at the center;
  shotgun, both assault rifles, bullpup and revolver each in a mirrored pair.

### Combat state

- `PlayerState`: `Health`, `LifeState`, `RespawnTick`, `SpawnSerial`, `Weapon`, `Ammo`, cooldown ticks,
  `Scoped`, `Pose`. Snapshot to everyone: life, weapon, scope, reload timer, stance, pose. Owner only:
  health, ammo, cooldowns.
- `InputButtons`: Jump, Crouch, Fire, Reload, Scope, Sprint. Server checks fire rate, ammo, reload via
  `Why…()`/`Can…` (`FireRefusal`, `ReloadRefusal`, `ScopeRefusal`).
- Health 100, respawn 2 s. Pistol: semi-auto, magazine, reload, unlimited reserve; numbers in the catalog.
- Reliable events: hit (marker to shooter, direction to victim), kill (feed), spawn, attacked (others draw
  tracer and sound).
- Spawns: `Marker3D` named `Spawn*` in the map. Pick at random by the match's `IRandom`, each allowed spawn as
  likely; skip spawns blocked by a hull and the player's last one.

### Client

- Shooter's own effects at once (muzzle flash, tracer, sound); damage, markers, kills only from server events.
- Viewmodel: the gun's hold plus both own arms, the mannequin cut at load to each arm's triangles, in the own
  color, reaching for the hold's nodes (see the hold decision above); drawn in the main frame by
  `ViewmodelMaterial` with its own FOV, so it never sinks into walls. Recoil; a reload dips the gun, bumps as the
  magazine goes in, racks on the way up. Others see the reload clip.
- Other players: same models in the interpolated `PlayerPose`.
- Dead: camera drops, "respawn in N" text.

### Assets

- `game/Models/<author>/<pack>/` with the pack's `License.txt`; only files in use.
- Each sound is an `AudioStreamRandomizer` `.tres` in `game/Audio/Sounds/` (variations, random pitch and
  volume). Paths only in `SoundPaths`. Buses Master / SFX / UI, each with a slider in the Esc menu.
- Models at real size, fixed in import settings, never scaled in code. Character faces +Z, turned 180°.
  Weapons point -Z, grip at origin; pistol and revolver 1.3× real length (mannequin hands ~1.4× real), long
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
