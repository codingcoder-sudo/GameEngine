# Physics Engine — 2D Game Engine Design

Date: 2026-12-05
Status: Draft for build

## Intent

Build a reusable 2D physics engine in C# that can later host the development of a
pixel-art 2D game (genre undecided). The deliverable is two layers plus a demo:

1. **Physics2D** — a pure, dependency-free 2D rigid-body simulation library.
2. **Game2D** — a game framework layer built on top of it (OpenGL window, rendering,
   input, camera, sprites/animation, tilemaps, simple scenes), so a game can be
   developed directly on these two projects.
3. **Sandbox** — a demo game/sandbox that exercises everything and proves the
   "build a game on top" story works.

## Goals

- Box2D-lite-style 2D rigid body physics: bodies, fixtures/shapes, contact
  generation, impulse solver, joints, raycasts, sensors, tilemap collision,
  one-way platforms, character controller helper.
- Fixed-timestep simulation (60 Hz default) suitable for deterministic-enough
  gameplay physics; variable rendering.
- Pixel-art-friendly rendering: nearest-neighbor sampling, pixel snapping,
  integer-zoom camera option, sprite batching, texture atlases.
- A modest but real game-framework surface: game loop, window, keyboard/mouse
  input, camera, sprite/animation, tilemap rendering + collision, entity/scene
  organization, physics debug drawing.
- Unit tests for all simulation logic (headless, no GL needed).

## Non-Goals (v1)

- No continuous collision detection (tunnelling prevention beyond clamped
  velocities); no soft bodies, ropes, or vehicles.
- No ECS framework — simple entity + component approach.
- No audio, no gamepad, no Tiled `.tmx` import in v1 (own simple tilemap format;
  Tiled import is a planned follow-up).
- No networked/multiplayer physics.
- No 3D.

## Constraints

- .NET 8 target for all projects (runtime 8.0.33 and SDK 10.0.114 installed;
  net8.0 keeps compatibility with MonoGame DesktopGL if that is chosen later).
- OpenTK 4.9.4 (pinned) + OpenGL 3.3 core. Windowing: GLFW 3.4 via
  `OpenTK.redist.glfw` (verified: that is OpenTK 4.9.4's backend). On this Wayland
  machine GLFW runs through XWayland (X0 socket verified present). Decision from
  builder review: backend chosen empirically; if window creation ever fails,
  fall back (XWayland env / alternate windowing) and document.
- SixLabors.ImageSharp used **only** in Game2D for PNG loading (Physics2D stays
  dependency-free).
- Dev machine: CachyOS (Arch), Wayland session, RX 6700 XT. Demo must run here.
- Pixel art: all texture sampling nearest-neighbor; camera offers pixel snapping.

## Architecture

Solution `PhysicsEngine.slnx` at repo root (SDK 10 `dotnet new sln` default
format; builder-review decision: keep .slnx, not classic .sln):

```
src/Physics2D/        pure physics library, zero NuGet dependencies, net8.0
src/Game2D/           game framework: Game2D.Graphics, Game2D.Input,
                      Game2D.Scene, Game2D.Tilemap, Game2D.DebugDraw
samples/Sandbox/      demo game built on Game2D
tests/Physics2D.Tests xUnit tests for Physics2D (headless)
tests/Game2D.Tests    xUnit tests for headless Game2D logic (camera, tilemap logic)
```

Dependency direction: `Sandbox -> Game2D -> Physics2D`. Physics2D never references
Game2D. A game project references Game2D (and transitively Physics2D).

### Physics2D

**Units:** simulation in meters; `World.PixelsPerMeter` (default 32) used by the
rendering/game layers for conversion. Gravity default (0, -9.81)*scale, positive-Y-up
internally; the game layer maps to screen space (Y-down) at render time.

**Math:** `Vec2` struct (full operator set, dot/cross/perp/rotate/normalize/reflect),
`Aabb` struct, helpers (clamp, lerp). No allocations in hot paths.

**Bodies:** `Body` with `BodyType` Dynamic/Static/Kinematic; position, rotation
(angle, radians), linear/angular velocity; force/torque accumulators; linear/angular
damping; gravity scale; `Enabled`; sleeping via per-body velocity-threshold + timer
(island-based sleeping is a follow-up). Fixed rotation option for 2D platformers.
Every body keeps previous-transform (sweep) fields from v1 so render interpolation
can be added later without breaking the public API (builder-review decision); v1
rendering draws current state, interpolation itself is a follow-up.

**Fixtures/Shapes:** `Fixture` (shape, density, friction, restitution, sensor flag,
fixture-level filter mask/category). Shapes: `CircleShape`, `PolygonShape`
(convex; hull cleanup on construction), `BoxShape` convenience. Compound bodies =
multiple fixtures per body. Mass properties computed from fixtures (density-based);
static bodies get zero mass.

**Broadphase:** spatial hash grid, cell size ~2x largest shape radius, rebuilt per
step (simple, allocation-light, fine for hundreds of bodies).

**Narrowphase:** circle-vs-circle, circle-vs-polygon, polygon-vs-polygon via SAT with
reference/incident face clipping producing up to 2-point manifolds. Contact IDs
(shape edges + feature ids) persisted across steps for warm starting.

**Solver:** sequential impulse with warm starting and accumulated impulses; Coulomb
friction clamped by normal impulse; restitution applied from pre-solve relative
velocity; Baumgarte position correction (bias) with a max correction clamp.
Default: 8 velocity iterations; position error is corrected through the Baumgarte
bias inside the velocity solver — there is no separate position pass in v1
(build decision; TGS-soft step is a follow-up).

**World:** owns bodies/joints/contact cache; `Step(dtFixed)` with accumulator helper
`Update(elapsed)`; gravity; queries: raycast (closest-hit and all-hits, with filter
callback), AABB overlap query, point query; events `ContactStarted/ContactEnded`
(subscription + per-fixture callbacks). `PreSolve` was dropped in v1 (build
decision): one-way logic is gated in contact generation instead, and gameplay
tweaks like bounce pads can ride `ContactStarted`.

**Joints:** `DistanceJoint`, `RevoluteJoint`, `PrismaticJoint`. Documented v1
decision: rigid only — no spring/damper softness and no joint limits; motors are
supported on revolute + prismatic (a motor-on joint wakes the sleeping dynamic
bodies it connects). Mouse joint implemented in the game layer on top of a
distance joint.

**Tilemap collision:** `TileMap` (tile size, grid of tile flags: Solid, OneWay).
v1 tilemap = in-memory grid + runtime construction API; **no file I/O in v1**
(builder-review decision: file format + Tiled import are follow-ups, and the v1
format will be the Tiled importer's migration target). Solid tiles merged into
horizontal runs -> static box fixtures (keeps body/contact counts sane). One-way
tiles get filtering at contact-generation time (build decision, replaces the
pre-solve idea): a fresh pair is accepted only when the body's previous bottom
edge was at or above the platform surface; an established contact is kept
(hysteresis), so bodies pass through from below/side and are caught from above.

**Character controller:** `CharacterController` in Physics2D — velocity-driven
assists on top of a normal **dynamic body with enforced `FixedRotation`** (build
decision 2026-12-05). The body carries a real box fixture (auto-created from the
def if absent), so walls/floors/crates/one-way gating are resolved by the regular
contact solver; the controller adds the platformer assists the solver can't do.
API: `CharacterControllerDef` (Width/Height/Density/SkinWidth/StepHeight/
SnapToGroundDistance/MaxFallSpeed/GroundCheckDistance), `Move(desiredVelocity)`
called once per fixed step before `Step` (sets horizontal velocity, clamps fall
speed, grounds-probe via 3 downward rays excluding own body, snap-to-ground on
small drops when previously grounded, ray-probe step-up with lift-and-drop and a
ceiling probe), `Jump(verticalSpeed)` (gated on grounded), `IsGrounded`,
`GroundFixture`. `Move` wakes the body so a sleeping character still obeys input.
Documented v1 limits (build decision): **no slope handling** (tilemaps build
axis-aligned boxes only; slopes are a follow-up), no coyote time / jump buffering,
no moving-platform carry, no ceiling sweep during step-up beyond the single
lift-corridor probe, horizontal control is direct velocity (acceleration/friction
are game-side).

**Debug drawing:** physics exposes a `DebugDrawData` sink (lines, circles, polygons,
transforms, contact points/joints) toggled per world; Game2D renders it. The sink's
categories (Polygons, Circles, Transforms, Contacts, Joints) map 1:1 to renderer
colors; it is rebuilt at the end of every step while enabled.

### Game2D

**Game/Engine:** `Game2DEngine` — creates OpenTK window + GL 3.3 core context, runs
the loop: `TimeService` (clamped delta accumulator, fixed-step count) drives the top
scene's fixed `Update`; `Render` draws once per frame at the display rate. The engine
calls `world.Step(FixedDeltaTime)` itself per step (never `World.Update`, which has
its own accumulator and would double-accumulate and starve per-step hooks like
`CharacterController.Move`). Scene stack (`Push`/`Pop`/`Change`); popping the last
scene or `RequestExit` stops the loop. Pixel-art defaults: nearest sampling, optional
integer camera zoom, vsync on.

> **M4a implementation notes (OpenTK 4.9.4):** the 4.9 `OpenTK` metapackage is
> settings-based — `GameWindow(GameWindowSettings, NativeWindowSettings)` from
> `OpenTK.Windowing.Desktop` (no old-style ctor); frame events are
> `Action<FrameEventArgs>` (no sender; `FrameEventArgs.Time` = seconds since
> previous event); `UpdateFrequency = 0` + `Vsync = On`; integer sizes use
> `OpenTK.Mathematics.Vector2i` (lowercase i); GL bindings live in the
> `OpenTK.Graphics` package (`OpenTK.Graphics.OpenGL.GL`); context request via
> `NativeWindowSettings.API/APIVersion/Profile/Flags`. Window creation is only
> exercised by `Run()`; `Tick`/`Render`/scene stack are headless-tested.

**Graphics:**
- `GraphicsDevice`: GL context wrapper — viewport tracking, per-frame clear,
  owns the sprite + debug-draw renderers (shader compile/link lives in
  `GlProgram`; each renderer owns its pipeline state).
- `Texture2D`: upload from pixel buffer (ImageSharp loads PNG -> RGBA32), mipmaps off,
  nearest filtering.
- `SpriteBatch`: batched quads, single shader, color tint, rotation/scale/depth,
  atlas-region support, pixel-snapping option, begin/end/draw API.
- `Camera`: position, zoom, world<->screen transforms, follow target with smoothing,
  pixel-snap mode.
- `SpriteSheet`/`TextureAtlas`: named regions from one texture; `AnimationClip`
  (frame list + fps), `SpriteAnimator` component (frame timing, loop, play/stop).

**Input:** `InputState` — keyboard (held/pressed/released per key), mouse (position
in window+world, button held/pressed/released, wheel delta), per-frame `EndFrame`
reset of pressed/released. Key codes mapped from OpenTK/SDL keysyms.

**Scene/Entity:** lightweight `Entity` (id, transform, enabled, parent-less flat list
per scene, tag) with components as plain classes attached via dictionary or fields:
`SpriteRenderer` (atlas region, tint, layer), `PhysicsBody` (wraps Physics2D body +
syncs transform each frame; optional `FixedRotation`), `TilemapRenderer`,
`SpriteAnimator`. `Scene` owns entities + a physics `World`, exposes
`Update(dt)`/`Draw()` (parameterless as shipped: the scene draws into the
engine-owned `Engine.SpriteBatch` — cleared by the engine each frame, submitted
per texture group via `Engine.FlushSprites(atlas)` — and owns its `Camera`;
`TilemapRenderer`/debug draw are called from `Draw` directly); systems run in
fixed order: input -> scene update -> physics step -> transform sync -> draw.

**Tilemap rendering:** `TilemapRenderer` draws visible tiles from an atlas with
camera culling; tile size in pixels; layer order support.

**DebugDraw:** renders Physics2D debug data (lines/triangles/circles) with a simple
GL line shader; toggle key bound in sandbox.

### Sandbox demo

- Tilemap level: ground, stepped platforms, one-way platforms.
- Player: sprite + `CharacterController` (run/jump), camera follow.
- Props: dynamic crates (boxes), balls (circles), a convex-polygon ramp; a seesaw
  (revolute joint) to show joints.
- Mouse: click-drag to grab the nearest dynamic body (mouse joint), right-click or
  key to fling.
- Keys 1/2/3 spawn box/ball/polygon at cursor; F2 toggles debug draw; F3 toggles
  pixel snap.
- Placeholder pixel-art sprites generated procedurally at startup (no external
  asset files needed to run the demo).

### Testing

xUnit, headless:
- Math: Vec2 ops, polygon area/centroid/inertia.
- Collision: circle-circle, circle-polygon, polygon-polygon manifold counts and
  features; SAT separation cases.
- Solver: free-fall matches expected kinematics; resting stack stays stable
  (low jitter, no sinking); friction stops a sliding box; restitution bounce
  heights; sleeping engages.
- Raycasts: hit/no-hit/filtering.
- Joints: distance keeps separation; revolute keeps anchors coincident.
- Tilemap: solid run merging; one-way platforms pass-through from below/side,
  catch from above; character controller walks, stops at walls, steps up.

## Build plan (milestones)

1. **M1 Scaffold:** solution, projects, references, packages, design doc, memory bank.
2. **M2 Physics core:** math, shapes, bodies, world, broadphase, narrowphase,
   solver — tests green (TDD).
3. **M3 Physics extras:** joints, sensors, raycasts, events, tilemap collision,
   one-way, character controller — tests green.
4. **M4 Game2D:** loop/window, graphics device, sprite batch, camera, input,
   textures/atlas/animation, tilemap renderer, debug draw, entities/scenes.
5. **M5 Sandbox:** demo game running on this machine; verify visuals/behavior.
6. **M6 Polish:** README (how to build a game on top), memory bank updated,
   final test run.

### M4 split (approved 2026-12-06)

Smoke-window-first ordering: settle the OpenTK/GLFW risk in the first milestone.

- **M4a — Engine skeleton + smoke window:** `TimeService` (clamp/accumulator/
  step count, headless-tested), `Game2DEngine` shell (scene stack, `Tick`/
  `Render` headless-tested; `Run()` = OpenTK window + fixed-update loop),
  `Scene` base class. Verified live on the user's machine to settle the
  OpenTK/GLFW/context risk early. Smoke program in Sandbox: drifting clear
  color proves the loop runs.
- **M4b — Headless systems (full TDD):** `Camera` (world<->screen, follow,
  pixel-snap), `InputState` (held/pressed/released, own key enum mapped from
  OpenTK later), SpriteBatch geometry (vertex building, tint/rotation/scale —
  no GL), atlas + animation timing, Entity/Scene + components, tilemap
  culling — all xUnit in `Game2D.Tests`.
- **M4c — GL layer** (split, all done code-side): **M4c1** pure render math
  (`RenderMath`, `Texture2D` CPU side); **M4c2** `Texture2D` GL upload
  (ImageSharp RGBA32 -> `PixelFormat.Rgba`), `GlProgram`, sprite shader,
  `GlSpriteRenderer` (one Draw = one texture); **M4c3** DebugDraw renderer
  (pure `DebugDrawGeometry` + GL `DebugDrawRenderer`, single-lines draw);
  **M4c4** `TilemapRenderer` (pure `TilemapGeometry` + batch-emitting
  renderer); **M4c5** `GraphicsDevice` (viewport/clear, owns both renderers;
  created on window `Load`, disposed on `Unload`) + engine wiring:
  engine-owned `SpriteBatch`, `Render()` = clear -> Begin -> `scene.Draw()`
  -> End, `FlushSprites(atlas)` submits one texture group and resets the
  batch. Smoke scene draws atlas + tilemap + crates + debug lines
  (user-hardware verified 2026-12-06).
- **M4d — Integration + mouse grab:** input -> scene wiring, mouse-joint
  grab/fling in the game layer (testable headless against a `World`), ends
  with a tiny visible scene.

### M4e split — engine hardening (approved 2026-12-06)

Two sub-milestones, each TDD (RED tests first), committed separately.
User-approved decisions: TOI/bullet-sweep CCD (not speculative contacts,
not motion clamp); soft solver scoped to contacts only; CCD first.

#### M4e1 — CCD (time-of-impact sweep)

> **Status: implemented & green (2026-12-06).** `World.Ccd.cs` + broadphase
> `QueryAabb` + `Collision.Collide(Transform)` overload; `CcdTests` 6/6, full
> suite 434/434. One deviation from the draft below: the t = 0 overlap skip is
> per-target, not per-body (see step 4).

Problem: a body moving further than the thinnest geometry per step tunnels
through it, because the pipeline only tests overlap at discrete poses.

Approach: per-step TOI sweep for fast bodies; roll the body back to the
first-touching pose; the existing narrowphase + solver then handle the
stop/bounce unchanged. No speculative contacts, no solver semantics change.

World configuration:

- `bool CcdEnabled { get; set; } = true;`
- `float CcdMinSweepDistance { get; set; } = 0.2f;` — meters per step
  (≈ 12 m/s at 60 Hz). A dynamic body whose `|LinearVelocity| * dt`
  reaches the threshold is swept. One global threshold; false positives
  only cost one cheap sweep, so no per-shape scaling.

Pipeline change in `World.Step` (only insertion point):

```
IntegrateVelocities(dt)
_broadphase.Build(_bodies)
if (CcdEnabled) SweepFastBodies(dt)        // may clamp poses
if (anyClamped) _broadphase.Build(_bodies) // re-propose pairs at clamped poses
UpdateContacts(dt) → SolveConstraints(dt) → IntegratePositions(dt) → ...
```

The second `Build` runs only when a clamp happened (fast bodies are rare;
zero extra cost on typical steps). It is required because a fast body's
pre-move AABB may not overlap the target's, so the first `Build` never
proposes the pair — after clamping, the rebuild makes the touch real.

`SweepFastBodies(dt)` algorithm:

1. Candidates: dynamic, enabled, awake bodies with displacement ≥ threshold.
2. Swept AABB = union of current `WorldAabb` and the AABB at
   `Position + LinearVelocity * dt`; query the broadphase for bodies in the
   cells covering that range — new internal `QueryAabb(Aabb, List<Body>)` on
   `SpatialHashBroadphase` (walk cells, dedupe body indices; bails out above
   a cell-count cap so a pathological sweep costs nothing).
3. Candidate filter (side-effect-free version of `ShouldPairCollide` rules):
   enabled, not joint-connected, owns ≥ 1 non-sensor fixture, not self.
4. Candidates already overlapping at t = 0 are skipped *individually* (the
   existing pipeline owns those pairs) but do not veto the rest of the sweep.
   Implemented as a per-target mark, not a whole-body skip: a crate resting on
   the ground (SAT keeps separation == 0 touching contacts) must still be
   swept against a wall further along its path. An early whole-body skip made
   the M4e1 RED tests tunnel — fixed during GREEN.
5. Otherwise binary-search t ∈ [0, 1], 12 iterations (≈ 1/4096 of a step;
   sub-millimetre at 120 m/s), for the earliest t where any fixture pair
   overlaps at the interpolated pose. Pose evaluation uses a new internal
   `Collision.Collide(Fixture, Transform, Fixture, Transform, out Manifold)`
   overload (public one delegates) — `Collide` only reads transforms today,
   so no body-state mutation is needed. Angle stays constant (linear sweep).
6. Earliest t* across candidates wins: set the body's `Position` to pose(t*)
   via the internal setter (NOT `SetTransform` — `PreviousTransform` must
   stay pre-move for render interpolation). Velocity is left untouched, so
   the solver's restitution target still sees the approach speed. Residual
   penetration at t* is ≤ search resolution (≈ mm), i.e. around `LinearSlop`
   → no Baumgarte pop.
7. At most one clamp per body per step.

Documented v1 limits:

- Linear sweeps only; pure angular tunneling (fast spin) not covered.
- Targets are evaluated at their current pose (no predictive motion) —
  conservative for fast-vs-slow; two mutually fast bodies are approximate
  (processed in body-list order).
- Kinematic targets are treated as static during the sweep.
- Character controller probes are untouched; CCD applies to body velocity
  like everything else, which also protects MouseGrab flings
  (MaxSpeed 20 m/s ≈ 0.33 m/step crosses the default threshold).

Tests — new `tests/Physics2D.Tests/CcdTests.cs`, RED first:

1. Fast crate (~100 m/s) into a 1 m wall — no tunneling (RED today).
2. Fast fall onto a thin (0.2 m) platform — no tunneling.
3. Restitution preserved: high-speed bounce off a wall, no penetration.
4. Sub-threshold bodies: identical trajectories with `CcdEnabled` true vs
   false (drift guard).
5. High-speed drop onto a crate pyramid — stable, no fall-through/explosion.
6. 20 m/s body (MouseGrab max) into a wall — stays inside.
7. Full suite green as regression gate. Note: the ~13 m/s scratch fast-fall
   scenario crosses the default threshold and must keep passing.

Risk: existing tests with bodies ≥ ~12 m/s could see position changes from
clamping. Mitigation: the regression gate catches drift; if a test's intent
is genuinely pre-CCD, pin it with `CcdEnabled = false` and document why.

Housekeeping (last step of M4e1): migrate the valuable scenarios out of the
scratch `SmokeReproTests.cs` into permanent test files, then delete it.

#### M4e2 — TGS-soft contacts (detailed design after M4e1 lands)

Scope (approved): contacts only; joints keep their Baumgarte bias (follow-up).

- Replace the per-point Baumgarte bias with a compliant spring-damper
  constraint (Box2D v3 formulation); softness exposed as a `World` parameter.
- Optional velocity substepping with warm-started impulses between substeps.
- RED benchmarks first: 10-box stack jitter/penetration metric; pop test on
  support removal. Tune defaults so the existing suite stays green or gets
  deliberate expectation updates.

## Risks / open items

- OpenTK windowing: backend verified as GLFW 3.4 via XWayland (X0 socket present);
  if window creation fails at runtime, fall back and document (builder-review
  decision: empirical choice, fallback allowed).
- Per-tile static bodies would explode contact counts; mitigated by run merging.
- Solver jitter on stacks: accept small jitter in v1; TGS-soft step is a follow-up.
- ImageSharp version/API drift: pin to a known major version.

## Left to the builder

- Exact class naming and file organization inside each project.
- Joint motor/limit/softness details (document whatever is chosen).
- Character controller algorithm details (sweep vs iterative; documented limits).
- Shader specifics for SpriteBatch/DebugDraw as long as pixel-art defaults hold.