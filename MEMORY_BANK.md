# MEMORY_BANK — Physics Engine (2D Game Engine)

Project root: `/mnt/data/Projects/Physics engine/`

## What this project is

A C# 2D game engine: pure physics library (`Physics2D`) + game framework layer
(`Game2D`, OpenGL via OpenTK) + `Sandbox` demo game. Target: later host the
development of a pixel-art 2D game (genre undecided as of 2026-12-05).

## Key decisions (2026-12-05)

- User asked: plan first, then build; engine must be usable to develop a game
  later (hence the Game2D framework layer, not just physics + demo).
- Architecture: `Sandbox -> Game2D -> Physics2D`; Physics2D is dependency-free.
- Target framework: net8.0 for all projects (runtimes 8.0.33 + 10.0.14 installed).
- Rendering: OpenTK 4.x, OpenGL 3.3 core. PNG loading via SixLabors.ImageSharp
  (Game2D only).
- Units: meters, PixelsPerMeter = 32 default, Y-up internally.
- Solver (updated at M4e2): TGS-soft contacts — sub-stepping (4×/step) instead
  of iterations, warm starting every sub-step at fixed anchors, soft
  spring–damper normal constraints with folded restitution, one relax pass per
  sub-step; joints keep Baumgarte bias (joint softness = follow-up); fixed
  60 Hz. See the M4e2 entries + DESIGN.md for the full picture.
- Design doc: `DESIGN.md` in project root.

## Environment facts (verified 2026-12-05)

- CachyOS (Arch), Wayland session (DISPLAY=:0, XDG_SESSION_TYPE=wayland).
- dotnet SDK: 8.0.133, 10.0.114; runtimes: NETCore 8.0.33, 10.0.14.
- NuGet reachable (api.nuget.org HTTP 200).
- MonoGame packages exist in ~/.nuget cache (user has used MonoGame before).
- GPU: AMD RX 6700 XT (12 GB VRAM), Ryzen 5 5600X, 32 GB RAM.
- GOTCHA: user locale is `en_IN` (maps to ISO8859-1). GLFW/OpenTK windows crash
  on Wayland with "Failed to create XKB compose table". GLFW picks the Wayland
  backend when WAYLAND_DISPLAY is set (not XWayland as earlier assumed).
  Per-process workaround (verified): run OpenTK apps with `LC_ALL=en_IN.utf8`
  or `LANG=en_IN.UTF-8` (both installed; user env sets no LC_CTYPE, so LANG
  drives it — the other LC_*=en_IN vars are non-ctype categories).
  - Recurred 2026-12-07: user ran bare `dotnet run --project samples/Sandbox`
    (README lacked this note — now added). Reproduced with a minimal
    window-creation probe; verified BOTH fixes work.
  - ROOT CAUSE (verified 2026-12-07): `/etc/locale.conf` sets `LANG=en_IN`
    plus 9 redundant `LC_*=en_IN` lines; `en_IN.utf8` IS generated. The
    earlier `set -Ux LANG en_IN.UTF-8` proposal was WRONG for this user:
    login shell is **zsh** (`/usr/bin/zsh`); fish is barely used (fish
    history ends Oct 17, `fish_variables` untouched since Oct 15 — the
    `set -Ux` never ran in fish). In zsh that command does NOT set LANG; the
    `-x` enables xtrace (the "strange things": `+cmd` spam), LANG unchanged.
    In bash it errors (`set: -U: invalid option`). Undo xtrace with `set +x`.
  - RESOLUTION (user-approved 2026-12-07, APPLIED 2026-12-08): fix
    `/etc/locale.conf` system-wide via
    `sudo sed -i 's/=en_IN$/=en_IN.UTF-8/' /etc/locale.conf` (flips all 10
    locale lines to UTF-8). `localectl set-locale LANG=` was rejected because
    it only sets LANG and leaves the 9 LC_*=en_IN lines. Original saved to
    `/etc/locale.conf.bak` (still en_IN). Verified: `localectl status` shows
    LANG=en_IN.UTF-8 and a fresh `LANG=en_IN.UTF-8` env resolves LC_CTYPE to
    en_IN.UTF-8. NOTE: the running session keeps the old LANG=en_IN until the
    user logs out/in or reboots; after that plain `dotnet run` works (no prefix).

## Layout

```
DESIGN.md            design document
MEMORY_BANK.md       this file
docs/                (empty for now)
src/Physics2D/       pure physics library
src/Game2D/          game framework (OpenTK, ImageSharp)
samples/Sandbox/     demo game
tests/Physics2D.Tests, tests/Game2D.Tests
```

Outside the engine folder (per user request):
`/mnt/data/Projects/PhysicsSimulator/` — windowed OpenTK test simulator
(references Physics2D via ProjectReference; own csproj, not in the solution).

## Progress log

- 2026-12-05: Design written; builder review dispatched; scaffolding next.
- 2026-12-05: M1 core types green (Vec2/Aabb/Mat22/Transform, shapes, Body,
  Fixture); narrowphase complete (circle-circle, circle-poly, poly-poly SAT
  with clipping, stable feature ids).
- 2026-12-05: M2 physics core green — World (fixed-step pipeline, contact
  cache + warm starting, Baumgarte, restitution, Coulomb friction, sleeping),
  spatial-hash broadphase. 101/101 tests pass. Bug fixed during testing:
  sleeping bodies were receiving solver impulses from static-ground contacts
  (fixed via IsActive check in ShouldPairCollide).
- 2026-12-05: Test simulator built at /mnt/data/Projects/PhysicsSimulator/
  (OpenTK GL 3.3 core, minimal shader renderer): ground/walls/ramp, box
  stack, bouncy balls; LMB spawn box, RMB spawn ball, Space wrecking ball,
  R reset, Esc quit; sleeping bodies render gray. Run with
  `LC_ALL=en_IN.utf8 dotnet run` (locale gotcha above).
- 2026-12-05: M3a raycasts green (115/115): Shape.RayCast (poly = half-space
  clipping in local space, circle = quadratic), World.Raycast/RaycastAll with
  sensor/disabled filtering and shouldHit filters. Semantics: direction
  length bounds the segment AND is the fraction denominator (fraction in
  [0,1]); rays starting inside a shape report no hit (Box2D-lite).
- 2026-12-05: M3b contact events + sensors green (122/122): World events
  ContactStarted/ContactEnded (Action<ContactEventArgs>, canonical id order,
  normal A->B); sensor fixtures tracked in a separate overlap cache and
  never solved; DestroyBody fires ContactEnded for cached overlaps;
  inactive (sleeping) pairs carry their cached contact/sensor overlap with
  Contact.Solve=false so no spurious end events fire while asleep.
- 2026-12-05: M3c joints green (133/133): DistanceJoint (scalar length
  constraint), RevoluteJoint (2x2 point-to-point + clamped angular motor),
  PrismaticJoint (perp-linear + rotation lock + clamped axial motor; NOTE:
  full point-to-point would over-constrain — axial slide is the free DOF).
  All joints: world-space anchors at CreateJoint -> stored as body-local
  offsets; Baumgarte bias in the velocity solver (no position pass); warm
  starting via accumulated impulses; solved interleaved with contacts in the
  same iteration loop (World.SolveConstraints). Lifecycle: CreateJoint
  validates (same-body / not-in-world -> InvalidOperationException), wakes
  bodies; DestroyJoint removes; DestroyBody drops attached joints; jointed
  pairs skipped in collision via _jointedPairs set rebuilt each UpdateContacts;
  sleeping dynamics woken when their joint partner is active
  (WakeJointPartner; static partners never wake). Solver constants and
  PointVelocity/ApplyImpulse helpers are now internal for joint access.
  Gotcha hit: `Math.Clamp` resolves to Physics2D.Math namespace — always
  `System.Math.Clamp`. Solution file is PhysicsEngine.slnx (not .sln).
- 2026-12-05: M3d tilemap + one-way platforms green (158/158).
  TileMap (src/Physics2D/TileMap.cs): in-memory grid, TileType
  Empty/Solid/OneWay; row 0 at bottom (Y-up); GetTile/SetTile/FillRect
  range-checked + inclusive; BuildBodies(world, origin) merges horizontal
  runs of equal type into one static centered-BoxShape body per run (OneWay
  runs get IsOneWay fixture), rebuild destroys previous bodies via
  World.DestroyBody; ClearBodies(); grid edits need an explicit rebuild.
  One-way: IsOneWay on FixtureDef/Fixture; gated per fixture-pair in
  World.UpdateContacts (now takes dt) before sensors/contacts so events and
  warm-start follow the same rule.
  Root-caused bug + fix: PreviousPosition == Position during UpdateContacts
  (positions integrate AFTER contacts), so a position-based gate is
  impossible. A pure velocity gate misreads the solver's Baumgarte separation
  velocity after a catch as "rising through" -> drops the contact -> body
  tunnels. Fix = hysteresis: pass hadContact (from the previous-step _contacts
  cache, canonical body-pair key) into OneWayAllows; an established contact is
  kept unconditionally, a fresh pair is accepted only when the mover's bottom
  was at/above the surface at the end of the previous step (reconstructed as
  current bottom - relativeVy*dt, since previousBottom is unavailable).
  Resting bodies always satisfy this (bottom = surfaceTop - slop), so they
  never lose contact; a jumping body exits the span in one step and the
  contact ends naturally (ContactEnded fires once).
  Test-expectation trap: bodies rest LinearSlop (0.01) INTO the surface
  (Box2D convention, same as solid ground), so a box on a platform top 0.25
  settles at y=0.74, not 0.75. Assert.Equal(..., 1) is wrong here (0.74->0.7,
  0.75->0.8 rounding boundary). Use the WorldTests convention:
  Assert.InRange(y, ideal-0.05, ideal+0.05).
  Next: character controller -> M4 Game2D.
- 2026-12-05: M3 review + remaining-scope fixes, all TDD (red confirmed first):
  - Motor-vs-sleeping fix (option b, user-approved): `internal virtual bool
    MotorEnabled => false` on Joint, overridden `=> EnableMotor` in
    Revolute/PrismaticJoint; World.Step joint-prep loop wakes sleeping dynamic
    bodies when BOTH joint bodies would otherwise be inactive and a motor is
    on. Note: CreateJoint wakes bodies unconditionally, so runtime motor
    enabling on an already-sleeping body is the case this covers. 3 tests;
    161/161.
  - Queries: `Shape.ContainsPoint` abstract (circle: len^2 <= r^2; convex CCW
    polygon: inside test vs every edge outward normal (d.Y, -d.X), boundary
    inclusive via PositionEpsilon); `World.QueryAabb(Aabb, shouldHit?)`
    (conservative: body WorldAabb prefilter + per-fixture ComputeAabb overlap)
    and `World.QueryPoint(Vec2, shouldHit?)` (exact, via Transform.ToLocal).
    Both include sensors (gameplay triggers), skip Enabled=false bodies,
    results in body creation order. 13 tests; 174/174. Test gotchas hit:
    FixtureDef is a struct — `Action<FixtureDef>` config lambdas silently lose
    mutations (pass by value instead); a half-extent-0.5 box rotated 45deg has
    corners at +/-0.707 on the axes, not +/-1.
  - Debug draw sink: src/Physics2D/DebugDrawData.cs — DebugLine/DebugCircle/
    DebugPolygon structs + DebugDrawData with 5 category lists (Polygons,
    Circles, Transforms, Contacts, Joints — map 1:1 to renderer colors in M4).
    World.DebugDrawEnabled (default false) + World.DebugDraw; Step calls
    PopulateDebugDraw at the end (enabled bodies only: polygon/box -> world
    vertex list, circle -> center+radius; dynamic/kinematic -> origin cross,
    two 0.1m lines; solved contacts -> 0.2m segment along the normal at each
    point, BodyA-local anchor transformed to world; joints -> anchor-to-anchor
    line); when disabled the sink is cleared. 9 tests; 183/183.
  - DESIGN.md updated to match shipped reality: PreSolve struck (decision:
    one-way gated in contact generation; bounce pads can ride ContactStarted);
    joints documented rigid-only v1 (no limits/springs) with motors on
    revolute+prismatic; solver section corrected to velocity-only + Baumgarte;
    one-way mechanism wording matches the hysteresis implementation.

- 2026-12-05: Character controller (engine layer, TDD; design approved in
  DESIGN.md before coding). New src/Physics2D/CharacterController.cs:
  `CharacterControllerDef` (Width 0.8, Height 1.8, Density 1, SkinWidth 0.02,
  StepHeight 0.5, SnapToGroundDistance 0.5, MaxFallSpeed 40,
  GroundCheckDistance 0.1) + `CharacterController(world, body, def?)`.
  Model: dynamic body + enforced FixedRotation, real box fixture (auto-created
  only when the body has no fixtures; existing fixtures kept), collisions via
  the regular solver; controller adds only solver-impossible assists:
  - Move(desiredVelocity) once per fixed step BEFORE world.Step: WakeUp,
    sets LinearVelocity.X directly (accel/friction are game-side), clamps
    fall to -MaxFallSpeed, then ProbeGround (3 rays across foot width at
    feet+0.1 reaching 0.1 below feet, filter `f.Body != body`), then
    snap-to-ground (only on grounded->airborne transition while vy <= 0:
    single ray down SnapToGroundDistance+0.1, teleport feet to hit, zero vy)
    and step-up (grounded + |vx| > 0.01: forward ray at feet+0.1 from body
    center, reach halfWidth+0.2 -> ceiling ray up StepHeight+0.1 at landing
    spot cancels lift -> drop ray from feet+StepHeight+0.05 down
    StepHeight+0.25; rise must be in (0.02, StepHeight+0.02]; teleport with
    SkinWidth clearance, zero vy). SetTransform wakes the body.
  - Jump(v) gated on IsGrounded (last Move); no-op in air (no coyote/buffer
    in v1). State: IsGrounded, GroundFixture.
  - Key raycast reliance: rays from inside a shape skip THAT shape only, so
    probes cast from inside the character's own box still see the world;
    drop-probe origin is kept above max landing height so it never starts
    inside the obstacle it would climb.
  - Documented v1 limits (DESIGN.md): no slopes, no coyote time/jump
    buffering, no moving-platform carry, single ceiling probe, direct
    velocity control.
  - 16 tests in tests/Physics2D.Tests/CharacterControllerTests.cs (walk,
    wall block, step-up low/high-wall/ceiling-cancel, snap small/large drop,
    jump+land, air-jump noop, one-way land-from-above + jump-through-from-
    below, crate push, MaxFallSpeed clamp, sleep wake). All green first run.
  - Suite: 199/199 passing; solution builds clean (ImageSharp license
    warning pre-existing). Next: M4 Game2D (renderer over DebugDrawData,
    sprite batching, input, mouse joint).

- 2026-12-06: M4 split recorded in DESIGN.md ("M4 split (approved 2026-12-06)"):
  M4a engine skeleton + smoke window (smoke-first to settle OpenTK/GLFW risk),
  M4b headless systems (camera/input/sprite geometry/atlas/entities/tilemap
  culling, full TDD), M4c GL layer (GraphicsDevice/Texture2D/SpriteBatch GL/
  DebugDraw/TilemapRenderer), M4d integration + game-layer mouse grab.

- 2026-12-06: M4a implemented and **verified live** (smoke window ran ~241s
  of simulated game time, clean exit; OpenTK/GLFW + GL 3.3 core + fixed loop
  all confirmed on the user's machine).
  New Game2D files: `TimeService.cs` (clamped delta accumulator; MaxFrameTime
  0.25 matching World convention; FixedDeltaTime defaults to World's step;
  non-positive deltas ignored; 9 tests), `Scene.cs` (OnEnter/OnExit/Update/
  Draw; Engine set on push, nulled on pop), `Game2DEngine.cs` (scene stack
  Push/Pop/ChangeScene; pop-last or RequestExit stops loop; Tick = time +
  fixed updates of top scene; Render = clear (windowed only) + scene.Draw;
  Run() = the only GL entry point; 10 tests). Class1.cs deleted. 19/19
  Game2D.Tests green; solution builds clean.
  - Engine loop design: the engine owns the fixed loop and will call
    `world.Step(FixedDeltaTime)` per step — never `World.Update` (its own
    accumulator would double-accumulate and starve per-step hooks such as
    CharacterController.Move). DESIGN.md Game2D section corrected accordingly.
  - **OpenTK 4.9.4 API facts (verified against the NuGet packages; needed
    for M4c):** the `OpenTK` metapackage ships no DLLs — bindings are split
    across sub-packages. `GameWindow` is in `OpenTK.Windowing.Desktop` and is
    settings-based only: `GameWindow(GameWindowSettings, NativeWindowSettings)`
    (no old-style ctor). Frame events are `Action<FrameEventArgs>` (no sender
    parameter); `FrameEventArgs.Time` = seconds since previous event. Set
    `UpdateFrequency = 0` (max rate; accumulator absorbs it) +
    `NativeWindowSettings.Vsync`; `RenderFrequency` is obsolete. Integer sizes:
    `OpenTK.Mathematics.Vector2i` (lowercase i) for `ClientSize`. GL 3.3 core
    requested via `API = ContextAPI.OpenGL`, `APIVersion = new Version(3,3)`,
    `Profile = ContextProfile.Core`, `Flags = ContextFlags.Debug` (enums in
    `OpenTK.Windowing.Common`). GL bindings: `OpenTK.Graphics` package,
    `OpenTK.Graphics.OpenGL.GL`. Run with `LC_ALL=en_IN.utf8` (locale gotcha).
  - Sandbox `Program.cs` is now the M4a smoke: 960x540 window, SmokeScene
    oscillates `ClearColor` with elapsed time; prints simulated seconds on
    exit. Physics2D suite untouched (199/199 as of last run).

- 2026-12-06: M4b implemented (headless systems, full TDD; 58 new tests,
  Game2D.Tests now 77/77; full suite 276/276).
  New Game2D files:
  - `Camera.cs`: world (m, Y-up) <-> screen (px, Y-down) transform, Zoom,
    PixelSnap, VisibleWorldSize, exponential follow (`Target` + `SmoothTime`,
    `t = 1 - exp(-dt/SmoothTime)`, never overshoots; SmoothTime <= 0 snaps).
    `PixelsPerMeter` defaults to 32 — must match World.PixelsPerMeter.
  - `GameKey.cs` / `MouseButton.cs`: engine-owned enums; GL layer maps
    OpenTK keys onto these later (gameplay never sees platform codes).
  - `InputState.cs`: held/pressed/released sets per key + mouse button,
    MousePosition (window px), WheelDelta accumulator; `EndFrame()` clears
    edges + wheel, never held. Re-reporting same state is a no-op.
  - `TextureAtlas.cs`: named pixel regions (duplicate/OOB rejected), UV
    conversion (u right, v down, matches PNG layout).
  - `AnimationClip.cs` + `SpriteAnimator.cs`: frame timing; loop wraps the
    frame INDEX via modulo while Time keeps accumulating (test-driven
    decision); non-looping holds last frame + IsFinished; Stop pauses;
    empty/zero-fps clips inert.
  - `SpriteBatch.cs`: geometry core only (no GL). Draw -> 4 vertices
    (Vec3 pos w/ depth z, Vec2 uv, Vector4 tint) + 6 indices (triangle list,
    offset per quad). Position/size in world meters when `camera` passed,
    pixels otherwise; null size = region pixel size (camera-converted).
    Rotation around quad center; scale multiplier; tint default opaque
    white; `maxQuads` capacity -> InvalidOperationException on overflow
    (M4c backend must flush/size accordingly). Begin/End present; End is a
    no-op hook for the GL backend.
  - `Entity.cs` + `Components.cs` (`IComponent` marker, `IUpdatableComponent`
    with Update(Entity, dt)): Entity = static-increment Id, Position/
    Rotation/Scale (default 1,1), typed component dict + insertion-order
    list; Add returns component for chaining. `Scene` extended: Entities
    list, AddEntity/RemoveEntity (nulls Entity.Scene), UpdateEntities uses
    snapshot iteration and skips entities removed mid-pass.
  - `TilemapCulling.cs`: `GetVisibleRange(map, origin, camera)` -> TileRange
    clamped to map (IsValid false when fully outside; floor on both edges,
    edge-touching tile included); `VisibleTiles` enumerates non-empty tiles
    row-by-row bottom-up. Consumed by M4c TilemapRenderer.
  Test-side notes: xUnit has no Assert.Equal(Vec2, Vec2, precision) —
  compare components; `file` modifier only on top-level types.
- 2026-12-06 (M4c recon): VERIFIED ImageSharp 4.1.4 `Rgba32` memory layout with
  a reflection + round-trip probe against the installed DLL: fields are laid out
  R@0, G@1, B@2, A@3; ctor is `(r,g,b,a)`; `CopyPixelDataTo` emits true RGBA
  byte order. => GL texture upload MUST use `PixelFormat.Rgba` +
  `PixelInternalFormat.Rgba` (NOT Bgra). The "ABGR/BGRA" advice found online
  applies to a different scenario/packing — do not follow it here. Also
  confirmed present in 4.1.4: `Image.Load<Rgba32>(string)`,
  `Image.Load<Rgba32>(Stream)`, `Image<T>.CloneAs<TPixel>()`.
  M4c design note: `SpriteBatch.Draw` bakes the camera via `WorldToScreen`, so
  batched vertices are already in SCREEN pixels (Y-down); the GL backend needs a
  screen->clip ortho with Y-flip (not a full view-projection). Depth test off +
  alpha blend on for v1; vertex z is carried but unused for GL depth in v1.
- 2026-12-06 (M4c1 DONE): Pure render math + Texture2D CPU side, TDD red-green.
  - `src/Game2D/RenderMath.cs`: static helpers, no GL. `ScreenToClipOrtho(w,h)`
    -> column-major 16-float matrix (x scale 2/w, y scale -2/h = Y flip, z
    pass-through, tx -1, ty +1); `PackSpriteVertices(IReadOnlyList<SpriteVertex>)`
    -> interleaved `[x,y,z,u,v,r,g,b,a]` per vertex (9 floats, `SpriteVertexFloatCount`
    / `SpriteVertexStrideBytes`); `CircleOutline(center, radius, segments)` -> Vec2[]
    starting at angle 0 walking CCW (Y-up), throws if segments < 3.
  - `src/Game2D/Texture2D.cs`: sealed IDisposable. CPU side only in M4c1:
    `FromImage(Image<Rgba32>)` (copies pixels), `FromFile(string)`,
    `FromStream(Stream)` (ImageSharp decode -> RGBA), `CreateEmpty(w,h)`
    (opaque-white fill). Exposes `Width`, `Height`, `PixelData` (IReadOnlyList<byte>,
    true RGBA row-major), `IsDisposed`. GL handle/upload + Dispose delete land in
    M4c2. Ctor rejects w/h <= 0 and buffer length != w*h*4.
  - Suite: Game2D.Tests 97/97 passing (77 prior + 20 new RenderMath/Texture2D).

- 2026-12-06 (M4c2 DONE): Texture2D GL upload + atlas loading + sprite shader +
  SpriteBatch GL backend. TDD for the CPU-side contract (6 new tests, red first);
  GL submission layer is thin, verified by compile-clean (real smoke draw is
  M4c5 on the user's machine). Suite: Game2D.Tests 103/103; full 302/302.
  - `Texture2D.cs` extended: `Handle` (uint, 0 until uploaded), `IsUploaded`,
    `EnsureUploaded()` — idempotent, lazy, GL-thread only; uploads RGBA bytes
    with `TexImage2D(Texture2D, 0, PixelInternalFormat.Rgba, w, h, 0,
    PixelFormat.Rgba, PixelType.UnsignedByte, pixels)` + nearest/nearest +
    clamp-to-edge (pixel-art crisp). Dispose deletes the texture when uploaded.
    Loading stays headless-safe (no context needed until EnsureUploaded).
  - `TextureAtlasLoader.cs`: `AtlasAsset` (Texture2D + TextureAtlas, disposed
    together) + static loader `FromFile(path, configure?)` / `FromStream` —
    ImageSharp decode to Rgba32 -> Texture2D + region map sized to the image;
    configure may be null (empty region map); texture disposed if configure
    throws. ImageSharp 4.1.4 has `SaveAsPng(string/Stream)` extensions
    (ImageExtensions) — used by tests to write fixtures.
  - `src/Game2D/Graphics/GlProgram.cs`: compile+link RAII wrapper; throws
    InvalidOperationException with driver info log on compile/link failure.
    **Handles are `int`** (see API facts below). `Use()`,
    `GetUniformLocation(name)` (-1 when optimized out), Dispose.
  - `src/Game2D/Graphics/SpriteShader.cs`: GLSL 330 core const sources.
    Attributes pinned via `layout(location=0..3)`: aPosition (vec2 screen px
    Y-down), aDepth (float), aTexCoord (vec2), aColor (vec4) — matches the
    packed vertex layout (9 floats, 36-byte stride), no BindAttribLocation.
    Uniforms: `uProjection` (mat4 screen->clip Y-flip), `uTexture` (sampler,
    unit 0). Straight (non-premultiplied) alpha: `texture * tint` for
    SrcAlpha/OneMinusSrcAlpha blending.
  - `src/Game2D/Graphics/GlSpriteRenderer.cs`: VAO + VBO + EBO; attribute
    pointers configured once in the VAO (stride 36, offsets 0/8/12/20).
    `Draw(texture, batch, viewportWidth, viewportHeight)`: no-op on empty
    batch; lazily uploads texture; re-uploads vertices+indices every draw
    (DynamicDraw, driver orphaning); caches projection by viewport size;
    blend on + depth test off; one Draw = one texture (contract mirrors the
    geometry core); DrawElements UnsignedInt. Dispose deletes VAO/VBO/EBO/
    program. All methods GL-thread only.
  - **OpenTK 4.9.4 API facts verified this session (bindings XML):**
    `CreateProgram()` / `CreateShader(ShaderType)` return **int** (no uint
    overload) — shader/program handles must be int. Single-arg
    `GetProgramInfoLog(int)` / `GetShaderInfoLog(int)` / `ShaderSource(int,
    string)` accept int only. Non-obsolete status query:
    `GetProgram(int, GetProgramParameterName.LinkStatus, out int)` — the
    `(uint, ProgramParameter, out int)` overload is OBSOLETE (CS0618).
    `GetShader` has only `ShaderParameter` overloads (no *ParameterName
    variant) and is NOT obsolete. `DrawElements(BeginMode, ...)` is
    OBSOLETE — use `DrawElements(PrimitiveType.Triangles, count,
    DrawElementsType.UnsignedInt, IntPtr)`. Confirmed members:
    GenTextures/GenBuffers/GenVertexArrays `(int, out uint)`; generic
    `TexImage2D<T>(target, level, internalFormat, w, h, border, format,
    type, T[])` and `BufferData<T>(target, size, T[], hint)`;
    `TexParameteri(target, TextureParameterName, int)` with
    TextureMinFilter/TextureMagFilter `.Nearest`, TextureWrapMode
    `.ClampToEdge`; `ActiveTexture(TextureUnit.Texture0)`; EnableCap
    Blend/DepthTest; BlendingFactor SrcAlpha/OneMinusSrcAlpha;
    BufferTarget ArrayBuffer/ElementArrayBuffer; BufferUsageHint
    DynamicDraw; `GetUniformLocation(int|uint, string) -> int`;
    `UniformMatrix4(int, int, bool, float[])`.

- 2026-12-06 (M4c3 DONE): DebugDraw renderer, TDD red-green (7 new tests, red
  confirmed first: CS0103). Suite: Game2D.Tests 110/110; full 309/309.
  - `src/Game2D/DebugDrawColors.cs`: 5 default category colors as
    `OpenTK.Mathematics.Vector4` (Polygon green, Circle light blue, Transform
    yellow, Contact red, Joint purple; all opaque). Games may substitute their
    own palette by building segments directly.
  - `src/Game2D/DebugDrawGeometry.cs` (pure, headless-tested):
    `DebugSegment` readonly struct (Vec2 Start/End screen px Y-down + Vector4
    Color) + static `Build(DebugDrawData, Camera, circleSegments = 24)`:
    polygons -> closed loop of edges (v0->v1...vn->v0) via camera; circles ->
    `RenderMath.CircleOutline` tessellation (world) -> same closed-loop
    treatment; Transforms/Contacts/Joints lines pass through 1:1. Each category
    gets its DebugDrawColors color. Throws on null data/camera or
    circleSegments < 3. Per-frame List allocation is accepted for v1 (debug
    only); pooling is a post-v1 follow-up.
  - `src/Game2D/Graphics/DebugShader.cs`: GLSL 330 core, layout-pinned
    attributes (0 = aPosition vec2 screen px, 1 = aColor vec4), uniform
    `uProjection` mat4 screen->clip; fragment = color passthrough.
  - `src/Game2D/Graphics/DebugDrawRenderer.cs`: VAO + dynamic VBO, vertex
    layout [x,y,r,g,b,a] (6 floats, 24-byte stride, offsets 0/8); one
    `DrawArrays(PrimitiveType.Lines, 0, count)` per frame for ALL categories
    (single draw call; 1 px line width — GL 3.3 core doesn't guarantee wider);
    projection cached by viewport size; blend on, depth off; no-op on empty
    sink. `Draw(world.DebugDraw, camera, viewportWidth, viewportHeight)` is
    the M4c5 wiring point. GL-thread only; compile-clean verified (smoke draw
    is M4c5).

- 2026-12-06 (M4c4 DONE): TilemapRenderer, TDD red-green (13 new tests, red
  confirmed first: CS0246). Suite: Game2D.Tests 123/123; full 322/322.
  - `src/Game2D/TilemapGeometry.cs` (pure, headless-tested):
    `SolidRegion = "solid"` / `OneWayRegion = "platform"` consts +
    `DefaultSpriteMap` (Solid→solid, OneWay→platform; Empty never mapped) +
    `TileWorldTopLeft(map, origin, x, y)` → world (min X, max Y) corner of the
    tile rect, pinned to TileMap's documented convention
    [origin + (x,y)*TileSize, origin + (x+1,y+1)*TileSize] (row 0 = bottom,
    Y-up). This is the point whose WorldToScreen projection is the quad's
    screen top-left — the Y-flip gotcha. Tile coords not validated (callers
    feed VisibleTiles output).
  - `src/Game2D/TilemapRenderer.cs` (no GL of its own — emits into
    SpriteBatch): ctor (map, origin, atlas, spriteMap = null → default map),
    properties Map/Origin/Atlas/SpriteMap. `Draw(batch, camera, depth = 0f)`
    iterates `TilemapCulling.VisibleTiles` (row-major bottom-to-top) and emits
    one camera-space quad per visible non-empty tile, sized TileSize m
    (region pixel size ignored). Unmapped TileTypes skipped; visible tile
    whose region is missing from the atlas throws KeyNotFoundException
    (fail-fast, mirrors SpriteBatch.Draw); batch overflow propagates.
    M4c5 wiring point: call inside the batch Begin/End window per frame.
  - No new OpenTK/API facts this round (renderer is batch-only, no GL calls).

- 2026-12-06 (M4c5 DONE — user smoke-verified on their GPU: sprites,
  tilemap, falling crates, and debug lines all render correctly):
  GraphicsDevice integration + engine wiring, TDD red-green (5 new tests in
  `tests/Game2D.Tests/GraphicsDeviceWiringTests.cs`, red confirmed first:
  CS1061/CS1729 on SpriteBatch/Graphics/FlushSprites + inaccessible
  AtlasAsset ctor). Suite: Game2D.Tests 128/128; full 327/327; build zero
  CS warnings (ImageSharp license notice pre-existing).
  - `src/Game2D/Graphics/GraphicsDevice.cs` (namespace `Game2D.Graphics`):
    GL-context wrapper owned by the engine. Ctor(viewportWidth, viewportHeight)
    creates `GlSpriteRenderer` + `DebugDrawRenderer` and sets the viewport;
    props Sprites/DebugDraw/ViewportWidth/ViewportHeight; `SetViewport(w, h)`
    (GL.Viewport + cache, throws on <= 0); `Clear(Vector3 rgb)`;
    `DrawSprites(Texture2D, SpriteBatch)` → Sprites.Draw with cached viewport;
    IDisposable disposes both renderers. Constructed on window `Load`,
    disposed on `Unload` (context still alive).
  - `src/Game2D/Game2DEngine.cs`: new `SpriteBatch` property (engine-owned,
    always available incl. headless — queues geometry, submission skipped
    without GL) and `Graphics` (null until window Load; disposed+nulled on
    Unload). `Render()` = `Graphics?.Clear(ClearColor)` → `SpriteBatch.Begin()`
    → `scene.Draw()` → `SpriteBatch.End()` (quads survive the frame until
    flushed). `FlushSprites(AtlasAsset)` = submit queued quads as one texture
    group (skipped headless) then `SpriteBatch.Begin()` reset — scenes call it
    per texture group inside Draw. `Run()` wires window events: `Load`/`Unload`
    are **`Action`** (NOT EventHandler — CS1593 gotcha), `Resize` is
    ResizeEventHandler (`args.Size` Vector2i) → SetViewport.
  - `src/Game2D/TextureAtlasLoader.cs`: `AtlasAsset` ctor internal → **public**
    (tests/samples construct texture+regions pairs directly).
  - `samples/Sandbox/Program.cs`: M4c5 smoke scene — procedural 96×32 PNG
    atlas via ImageSharp (solid/platform/crate 32×32 regions) loaded through
    `TextureAtlasLoader.FromStream`; 30×10 TileMap (ground row + 3 one-way
    platform runs) built with `BuildBodies(world, origin)`; up to 4 dynamic
    crates (0.8 m box, density 1) dropped every 1.5 s onto the platforms;
    `world.DebugDrawEnabled = true`; Draw = TilemapRenderer + crate quads into
    `Engine.SpriteBatch` (crate sprite top-left = body.Position − half,
    rotation = body.Angle, camera-space) → `Engine.FlushSprites(atlas)` →
    `Graphics.DebugDraw.Draw(world.DebugDraw, camera, w, h)`. Camera 960×540
    viewport, Position (15, 5), PixelsPerMeter synced to world.
  - OpenTK 4.9.4 API facts added: `GameWindow.Load`/`Unload` are `Action`
    events; `NativeWindow.Resize` is `ResizeEventHandler` with
    `ResizeEventArgs.Size` (Vector2i); `ClientSize` is a property.
  - ImageSharp 4.1.4 confirmed usable in samples with the same patterns as
    tests: `img[x, y] = new Rgba32(r,g,b,a)` indexer + `SaveAsPng(stream)`.
  - M4c milestone (M4c1–M4c5) COMPLETE as of the user's smoke run.

- 2026-12-06 (Git set up and pushed to private repo — complete):
  - Repo: `git init -b main` at project root; **SHA-256 object format is
    required** — plain SHA-1 init fails fetch with "mismatched algorithms:
    client sha1; server sha256" (this GitHub repo uses sha256). Fixed via
    `git init -b main --object-format=sha256`.
  - Identity is **repo-local only** (global config untouched, per user):
    `user.name codingcoder-sudo`, `user.email business.workstuff1@gmail.com`.
    Global config still has the old/invalid identity (Divyanshu Joshi /
    "30793526") — other projects keep it; do not "fix" it without asking.
  - Remote: `origin` = https://github.com/codingcoder-sudo/GameEngine.git
    (user-created; root commit f80963c = 2-line README, authored via GitHub
    web with the noreply address). Local `main` tracks `origin/main`.
  - `.gitignore`: bin/, obj/, *.user, *.suo, .vs/, .idea/, *.swp, *.log,
    TestResults/. Commit 323a00d (amended from 721725c pre-push): 95 files,
    11883 insertions (M1–M4c5, 327 tests); secret-scan clean; no build
    artifacts. MEMORY_BANK.md IS committed (user chose private repo +
    commit everything).
  - Repo made **PRIVATE** by user (verified via `gh repo view`). gh CLI
    authenticated as codingcoder-sudo (HTTPS, `repo` scope token).
  - Pushed 2026-12-06: `git push origin main` → f80963c..323a00d; local and
    remote in sync. Future pushes: plain `git push` (tracking is set).
  - Locale gotcha reminder for GUI runs: `env LC_ALL=en_IN.utf8` (Fish).

- 2026-12-06 (M4d1 DONE — input mapping + wiring, TDD red-green):
  - **BUILD BLOCKER + FIX (important):** the repo is SHA-256 object format, and
    the machine now resolves to **dotnet SDK 10.0.114** (8.0.133 also installed;
    no global.json). SDK 10 **auto-imports SourceLink**, whose Git target
    (LibGit2Sharp) cannot read the repo: `error: Unsupported repository
    extension 'objectformat'` on every build/test. We don't embed Source Link
    metadata, so the fix is a new repo-root **`Directory.Build.props`** setting
    `<SuppressImplicitGitSourceLink>true</SuppressImplicitGitSourceLink>` (the
    SDK's own documented suppression hook). No system/SDK/repo-format change;
    builds are clean again. If a future SDK renames this hook, re-probe before
    assuming.
  - `src/Game2D/OpenTKInputMapper.cs` (pure, no window/GL): maps OpenTK
    (GLFW) enums onto engine `GameKey`/`MouseButton`; null = no engine
    equivalent. **Keys map by NAME** (`Enum.TryParse(key.ToString())`, guarded
    `!= GameKey.None`) — shared names are 1:1; punctuation/numpad/Super/Menu/
    lock/F13+ fall through to null. **Mouse buttons map by VALUE**, not name:
    0→Left, 1→Right, 2→Middle, else null (Button4..8). See the enum trap below.
  - `Game2DEngine`: new `Input` property (`InputState`, always available incl.
    headless). `Tick` restructured so `Input.EndFrame()` runs **once at the end
    of every frame even with no scene** (was an early `return` on null scene) —
    after all owed fixed steps have read the edges. `Run()` wires window input
    events (see API facts): KeyDown/KeyUp→SetKeyHeld, MouseDown/MouseUp→
    SetMouseButtonDown, MouseMove→SetMousePosition (window px Y-down),
    MouseWheel→AddWheelDelta; unmapped keys/buttons ignored; GLFW key-repeat is
    absorbed by InputState's same-state no-op. **This wiring needs a live
    window → verified in the M4d3 smoke run, not headless.**
  - Tests: `OpenTKInputMapperTests` (67) + `EngineInputWiringTests` (3). Suite:
    Physics2D 199 + Game2D **198** = **397/397**. Also fixed two analyzer
    warnings surfaced under SDK 10's xUnit analyzers: xUnit2013 (Assert.Single
    in EntityAndCullingTests) and xUnit1025 (duplicate InlineData — see trap).
  - **OpenTK 4.9.4 input API facts (reflection-probed, no window created):**
    all input events are `Action<T>` (NOT EventHandler). `KeyDown`/`KeyUp` →
    `KeyboardKeyEventArgs` (`.Key` is `Keys`, has `.IsRepeat`); `MouseDown`/
    `MouseUp` → `MouseButtonEventArgs` (`.Button`); `MouseMove` →
    `MouseMoveEventArgs` (`.Position`, window px Y-down); `MouseWheel` →
    `MouseWheelEventArgs` (`.OffsetY`). Enums `Keys`/`MouseButton` live in
    `OpenTK.Windowing.GraphicsLibraryFramework`.
  - **ENUM ALIAS TRAP (caused 6 red tests — the mapper keys off values):**
    `MouseButton` declares `Left=0`/`Right=1`/`Middle=2` as ALIASES of
    `Button1=0`/`Button2=1`/`Button3=2` (and `Button8=Last=7`). For an aliased
    value `.ToString()` returns the FIRST-declared name (`Button1`, not `Left`),
    so a name-based lookup silently fails → must switch on the GLFW value
    contract. `Keys` has one alias too: `LastKey==Menu==348` (both → null,
    harmless). xUnit1025 also fires on InlineData rows that are value-equal
    even with distinct names (`Button8`+`Last`) — list only one.
  - Next: M4d2 game-layer MouseGrab (velocity-steering drag, headless vs World).

- 2026-12-06 (M4d2 DONE — MouseGrab, TDD red-green; committed 553e190 + next):
  - `src/Game2D/MouseGrab.cs` (sealed class, headless, no GL): velocity-
    steering drag, deliberately NOT a Physics2D joint. Knobs: `Gain` (1/s,
    default 15 — desired speed = offset × Gain), `MaxSpeed` (default 20 m/s),
    `DeadZone` (default 0.05 m — velocity zeroed inside, anti-jitter).
    `TryGrab(world, worldPoint)` hit-tests via `World.QueryPoint` with
    filter `Type != Static && !IsSensor` (so Dynamic AND Kinematic are
    grabbable; overlaps → first in body/creation order wins; re-grab replaces
    target). Grabs `WakeUp()` the body. `Update(cursorWorldPos)` — no dt —
    called once per fixed step BEFORE `world.Step`: auto-releases if body
    disabled, wakes sleeping bodies before steering (sleeping bodies are
    skipped by integration), clamps to MaxSpeed preserving direction.
    `Release()` leaves velocity untouched = fling.
  - Usage: `grab.Update(camera.ScreenToWorld(input.MousePosition)); world.Step(dt);`
  - Tests: `MouseGrabTests` (18) vs a real zero-gravity World. Suite:
    Physics2D 199 + Game2D **216** = **415/415**.
  - **FLOATING-POINT TEST GOTCHA:** `Assert.Equal(new Vec2(5,0), v)` failed
    with "Expected: (5, 0) Actual: (5, 0)" — the clamp computes
    `150 * (5/150)` which is inexact, and Vec2's ToString rounds the display.
    Never assert exact equality on computed floats; use component-wise
    `Assert.Equal(expected, actual, precision)`. (Exact assignment like
    `= Vec2.Zero` is fine.)
  - Next: M4d3 capstone Sandbox scene (character controller + camera follow +
    mouse-draggable crates + tilemap + F1 debug + ESC exit) and user smoke run.

- 2026-12-06 (M4d3 capstone written — awaits user hardware smoke run):
  - `samples/Sandbox/Program.cs` fully rewritten as the M4d3 capstone scene:
    1280x720 window; 80x20 tilemap level (ground, end walls, three one-way
    platforms with tops at y = 4/7/4 — each ~3 m above the previous, jump
    apex ~3.7 m so all reachable — 1 m solid step pillar at x 44-46, crate
    pyramid at x ~ 56, two loose crates on platforms).
  - Player: dynamic body at (4, 2) + `CharacterController` (auto 0.8x1.8 box,
    FixedRotation). A/D = RunSpeed 6 m/s direct velocity, Space = Jump 8.5
    m/s (grounded-gated by the controller). NOTE: `Width`/`Height` live on
    `CharacterControllerDef`, NOT on the controller — scene uses matching
    constants `PlayerWidth/PlayerHeight` for sprite stretch.
  - Camera: `Target` = player pos + (0, 0.5) bias, `SmoothTime` 0.12 s,
    `Update(dt)` per fixed step; viewport/PixelsPerMeter synced in OnEnter.
  - MouseGrab wiring: `WasMousePressed(Left)` -> `TryGrab(world,
    camera.ScreenToWorld(input.MousePosition))`; `WasMouseReleased(Left)` ->
    `Release()` (fling); `Update(cursor)` once per fixed step before
    `world.Step`. Edges persist across sub-steps within a frame (EndFrame is
    per display frame) — repeat TryGrab/Release calls are harmless no-ops.
  - F1 toggles `World.DebugDrawEnabled` (guard the DebugDraw.Draw call with
    it — `PopulateDebugDraw` only runs when enabled, so the buffer goes
    stale otherwise); ESC -> `Engine.RequestExit()`. Atlas extended to
    128x32 with a "player" region (96,0) stretched to the 0.8x1.8 box.
  - Build clean, full suite still 415/415. PENDING: user smoke run
    (`env LC_ALL=en_IN.utf8 dotnet run --project "samples/Sandbox"`) —
    movement, jump reachability, crate drag/fling, camera feel, F1, ESC.

- 2026-12-06 (M4d3 smoke-run bug triage — #2 confirmed + fixed; #3/#4 need user repro):
  - User hardware smoke run reported 4 bugs; A/D movement verified fine.
  - **#2 (jump dropped right after landing) — root-caused, fixed, regression-tested.**
    `SandboxScene.Update` called `Jump()` before `Move()`; `Jump` gates only on
    `_grounded` from the *previous* `Move`, so a Space press on the frame after
    landing read stale `IsGrounded=false` and was dropped. Headless repro: feet
    0.11 m up falling at 6.6 m/s (lands during one step) — old ordering drops
    the jump, Move-before-Jump fires it (vy ≈ +8). Fix: swapped the two calls in
    `samples/Sandbox/Program.cs` (comment documents the contract). Regression
    test: `Jump_on_the_frame_after_landing_only_works_when_Move_runs_first` in
    `CharacterControllerTests.cs`. Known v1 limitation unchanged: no coyote
    time / jump buffering, so a press *during* the airborne frame is still dropped.
  - **#3/#4 investigation so far — no engine glitch reproduced headlessly.**
    Scratch harness `tests/Physics2D.Tests/SmokeReproTests.cs` (UNCOMMITTED, 12
    tests): drops onto crate rows (middle/seam/end/past-row), sandbox-faithful
    3-2-1 pyramid drop, ~13 m fast fall, running drop while holding D, pure
    dynamic box drop (no controller), player-on-crate against tall wall, player
    pushing crate into wall — all pass; no fall-through, no teleport.
    Step-pillar variant (crate against pillar x 44–46 top y=2, player on crate
    feet 1.78, push right): behavior is CORRECT — `TryStepUp` lifts the player
    onto the pillar (rise 0.22 < StepHeight 0.5; single ~0.94 m snap), player
    walks across, falls off the right side, lands on the ground. Two false
    alarms during triage: (1) test ground halfWidth 40 didn't cover x 43–46 so
    the crate legitimately fell into the void; (2) initial assert wrongly
    expected the player to be blocked by a 1 m pillar (it's step-up-able).
  - Remaining suspects for #3/#4 (user created those setups by dragging crates
    with MouseGrab): (a) `MouseGrab.TryGrab` accepts the PLAYER's own body
    (filter is only `Type != Static && !IsSensor`) — clicking on/near the
    player grabs and steers it (Gain 15, MaxSpeed 20; DeadZone 0.05 zeroes
    velocity, which can freeze the player mid-air); (b) steering a crate into
    the player/stack/pillar at up to 20 m/s. No headless MouseGrab repro
    written yet — asked user for exact repro steps.
  - Full suite after fixes: **428/428** (Physics2D 212 incl. 12 scratch +
    Game2D 216). Sandbox builds clean with the ordering fix.

- 2026-12-06 (M4e1 DONE — CCD, TDD red-green; housekeeping included):
  - `src/Physics2D/World.Ccd.cs` (new partial): per-step TOI sweep for fast
    bodies. After `IntegrateVelocities` + broadphase build, before
    `UpdateContacts`: dynamic non-sensor bodies with `|v|·dt >=
    CcdMinSweepDistance` get a swept-AABB broadphase query
    (`SpatialHashBroadphase.QueryAabb`, dedupe via `_querySeen`, bail-out
    cap `MaxQueryCells = 4096`); first touch found by 8-sample march +
    12-iteration bisect on the angle-constant linear sweep
    (`Collision.Collide(Fixture, Transform, Fixture, Transform, out
    Manifold)` — new overload; Body overload delegates, no body mutation);
    clamp via internal `Position` setter + `RefreshWorldAabb()` (NOT
    SetTransform — keeps PreviousPosition pre-move, doesn't touch sleeping);
    velocity untouched, solver zeroes normal velocity at the clamped contact.
    Conditional broadphase rebuild only when a clamp happened.
  - Config on `World`: `bool CcdEnabled = true`, `float
    CcdMinSweepDistance = 0.2f` (m/step ≈ 12 m/s at 60 Hz).
  - **Per-target t=0 skip (the GREEN-phase bug):** candidates already
    overlapping at t=0 are skipped individually, not whole-body — a crate
    resting on the ground (SAT keeps separation==0 contacts) must still be
    swept against a wall further along its path. An early whole-body skip
    made the RED tests tunnel; fixed with `_ccdTouchingAtStart` marks.
  - `RebuildJointedPairs()` moved from `UpdateContacts` to top of `Step`
    (CCD clamps poses before contacts are rebuilt).
  - Tests: `CcdTests.cs` 6/6 (fast crate 100 m/s, fast fall onto 0.2 m
    platform, restitution bounce, pyramid drop, MouseGrab 20 m/s guard,
    drift guard: sub-threshold trajectories identical with CcdEnabled
    true/false, precision 5 — no drift found, no pre-CCD pinning needed).
  - Housekeeping: `SmokeReproTests.cs` (12 scratch tests) migrated →
    `IntegrationScenarioTests.cs` (11 tests: step-pillar traversal, wall
    blocking ×2, pyramid drop, crate-row Theory ×4, fast fall ~15 m/s
    [crosses the CCD threshold — passes with CCD on], running drop,
    pure-dynamic drop) then deleted. Bug-#2 repro NOT migrated (already
    covered by `CharacterControllerTests.Jump_on_the_frame_after_
    landing_only_works_when_Move_runs_first`). Migration fix: the scratch
    "seam" case's `+0.4f` landed on crate 1's center, not the crate 0/1
    seam — corrected to the true midpoint; the straddling player lands on
    the crates and stays grounded.
  - Full suite: **433/433** (Physics2D 217 + Game2D 216). Physics2D count
    trail: 212 (incl. 12 scratch) → +6 CCD = 218 → migration (−12 scratch,
    +11 integrated) = 217. Build clean (only the known ImageSharp
    Debug-license warnings).
  - Next: M4e2 design (written same day — see next entry).

- 2026-12-06 (M4e2 DESIGN — TGS-soft contacts; full design in DESIGN.md,
  awaiting user review; NO code yet):
  - Replaced the M4e2 placeholder in DESIGN.md with the full design; the
    "Risks" stack-jitter bullet now points at it.
  - Anchor: solver2d `s2Solve_SoftStep` (canonical minimal TGS Soft Step —
    loop/prepare/solve/warm-start all re-verified in full against source),
    cross-checked vs Box2D v3. v3-only extras explicitly OUT of M4e2:
    speculative contacts, separate post-loop restitution stage, relax pass,
    joint softness. No hard-Baumgarte fallback path (rollback = git revert).
  - Decisions (presented with the design, two flagged for user):
    - Config: `ContactHertz = 30` (setter rejects ≤ 0), `ContactDampingRatio
      = 10`, `SubStepCount = 4` replacing `VelocityIterations` (8; no external
      refs — verified). Static pairs at 2× hertz; hertz clamp `0.125·inv_h`
      (v3; default sits exactly at it at 60 Hz/4); `MaxCorrectionVelocity`
      reused as the soft push cap (references cap tighter: s2 2, v3 3 m/s).
    - Restitution (open point): FOLDED into the soft target — keep today's
      `RestitutionTarget` sampled at narrowphase; target-met + Pn ≥ 0 clamp
      prevent double-apply across substeps. v3-style armed stage = follow-up.
    - Slop (open point): NO `LinearSlop` subtraction in the soft push (neither
      reference does); resting penetration 0.01 → sub-mm spring deflection
      (≈ 0.3 mm estimate). `LinearSlop` stays for joints. Pinned tolerances
      mapped loose enough (WorldTests, 4× OneWayPlatformTests, CcdTests,
      CharacterControllerTests wall); RED confirms, stale comments reworded.
    - Joints: keep Baumgarte, solved EVERY substep via `PrepareBodies(dt)` with
      FULL-step dt (total correction `Baumgarte·err` unchanged; per-substep
      `inv_h` would overshoot ×N). `Joint.cs:57` doc comment updated.
    - Per-point prepare bakes: fixed anchors rA0/rB0 (s2 "Fixed" variant —
      velocity, mass terms, impulse application, warm start), `SeparationBase
      K` with absolute drift-free `s` formula (verified s(0) = separation0),
      coefficients `BiasRate/MassScale/ImpulseScale`, `NormalMass/TangentMass`.
      `ContactPoint.Bias` removed; FeatureId impulse carry-over stays.
    - Substep solve (our convention): `target = MassScale·min(BiasRate·pen,
      MaxCorrectionVelocity) + RestitutionTarget`; `dnPn = NormalMass·(target
      − vn) − ImpulseScale·Pn`; Pn clamped ≥ 0. Algebraically identical to s2
      line 128 / v3 soft push. Warm start EVERY substep; decay cancels it at
      the fixed point (steady-state `Pn = c·BiasRate·pen·NormalMass`).
    - Gravity moves into the substep loop; CCD still once per step BEFORE
      substeps on pre-gravity velocity (Δ ≤ g·dt ≈ 0.16 m/s vs 12 m/s
      threshold; CcdTests gate; documented fallback: gravity once pre-sweep).
    - Broadphase/narrowphase/sleeping/OneWayAllows unchanged (once per step);
      AABB refresh consolidated to once per step; friction model unchanged,
      solved per substep; no speculative branch, no relax pass.
  - RED-first plan: new `SoftContactTests.cs` — (1) 10-box stack settle
    metrics (pen ≤ 0.005, jitter ≤ 0.02 initial), (2) support-removal pop,
    (3) restitution bounce apex ≈ e²·h, (4) sub-mm static rest (true RED vs
    today's slop floor), (5) SubStepCount=1 stability, (6) hertz setter
    validation. Full-suite 433 regression gate incl. joint tests.
  - Next: user reviews design (restitution + slop choices flagged); after
    approval implement TDD red-green, commit separately (do not push).

- 2026-12-07 (M4e2 DONE — TGS-soft contacts, TDD red-green; full suite
  **439/439**: Physics2D 223 = 217 + 6 SoftContactTests, Game2D 216; design
  commit 3accedd, implementation committed separately, NOT pushed):
  - GREEN pipeline (World.cs): per step — CCD, `WakeSleepingBodies()`
    pre-pass, UpdateContacts, `PrepareSoftContacts` (bake anchors/K/
    coefficients/restitution targets), joints `PrepareBodies(dt)` once; then
    per sub-step: IntegrateVelocities(h) → WarmStartContacts → joints
    SolveVelocityConstraints → `SolveContactsSoft` → IntegratePositionsSub →
    `SolveContactsSoft(useBias: false)` (relax). Gravity lives inside the
    sub-step loop; AABB refresh consolidated to once per step.
  - Algebra (cross-checked vs solver2d s2Solve_SoftStep:128 + Box2D v3.2.0):
    `push = min(BiasRate·max(−s,0), MaxCorrectionVelocity)` raw;
    `bias = −target`; `dnPn = −NormalMass·(MassScale·vn + MassScale·bias)
    − ImpulseScale·Pn`; Pn clamped ≥ 0; **MassScale applied EXACTLY ONCE**
    (double-application was a RED-phase bug caught by cross-checking).
    s2 coefficients verified identical (ω=2π·hertz, a1=2ζ+hω, c=hωa1,
    biasCoefficient=ω/a1 raw, ImpulseScale=1/(1+c), MassScale=c·ImpulseScale);
    separation K-form verified identical to s2 `adjustedSeparation`; warm-start
    semantics verified (re-applies stored P·n/t at baked anchors every
    sub-step without resetting NormalImpulse). Hertz clamp order = v3 order
    (clamp base to min(hertz, 0.125·inv_h) FIRST, then 2× for static pairs).
  - **Restitution fold = REPLACEMENT** (deviation from the design sketch's
    literal additive formula): an armed RestitutionTarget replaces the
    position push; adding injects energy (measured effective e ≈ 0.66 for
    configured 0.5). Target re-baked every step in PrepareSoftContacts from
    the pre-solve approach velocity, gated by RestitutionVelocityThreshold;
    self-disarms once the body separates. DESIGN.md reconciled.
  - **Relax pass ADOPTED (scope update, empirically justified):** one pass
    per sub-step after position integration, contacts only (joints keep
    Baumgarte per scope). Anchor semantics verified (solve_soft_step.c:106–
    119: useBias=false → bias=0, massScale=1, impulseScale=0 for s ≤ 0).
    A/B on the 10-box stack: max |v| 0.214 → ≤ 0.010. Anchor iteration-count
    fact (settles 1-vs-2 passes): solver2d gates relax on `extraIterations
    > 0` and runs it EXACTLY ONCE per sub-step — the sample's
    `secondaryIterations = 2` only enables it (no inner relax loop; same in
    solve_tgs_soft.c). One unconditional pass = anchor default behavior.
  - **Relax × restitution skip (our own design decision — no anchor
    guidance):** relax skips the normal solve for points with an armed
    RestitutionTarget (friction still runs). Without it, relax hard-solves
    vn→0 for every point, erasing the bounce the biased pass applied in the
    same sub-step → apex collapse (Restitution_BounceHeight_Preserved failed
    with relax on, passed off). solver2d's `contact->restitution` is
    vestigial (computed by the mix law in contact.c, never consumed by any
    solver — Box2D-v2 leftover), so the anchor offers no guidance here.
  - **Speculative contacts A/B tested and REJECTED (final):** with the
    `s > 0` speculative branch on, the spec-only stack never settled
    (sustained max |v| 0.5–0.76). Keep non-speculative handling: push = 0
    for s > 0; relax applies regardless of s's sign (anchor routes s > 0 to
    the speculative branch in BOTH passes — documented deviation, do not
    reopen). Env-var experiment toggles + DiagStackTrace.cs removed before
    commit.
  - **Sleep/wake limit cycle FIXED:** sub-stepping exposed a 45-step breathing
    cycle (stack collapse at step 52, max |v| 0.314). Root cause: pair
    iteration order in UpdateContacts made `(box0, ground)` inactive (carried,
    Solve=false) while box 0 still slept, BEFORE `(box0, box1)` woke it —
    box 0 woke unsupported. Fix: fixed-point `WakeSleepingBodies()` pre-pass
    over all broadphase pairs (excluding jointed pairs) runs before ANY pair
    activity is decided; `ShouldPairCollide` is now a pure query (wake side
    effects removed via `TryWake`). Verified: spike 0.314 → 0.0029 (>100×),
    no periodic spikes over 200 steps, sleepers accumulate (1→3→5), step-180
    max |v| ≈ 3e-05.
  - **Joint mapping deviation (documented):** `PrepareBodies(dt)` ONCE per
    step (caches step-start anchors + full-step Baumgarte bias, applies
    warm-start once), `SolveVelocityConstraints()` every sub-step against the
    cached state — keeps M4e1's joint structure intact. The design sketch's
    "anchors re-derived each sub-step" was NOT implemented.
  - Rest penetration = spring deflection g/ω² ≈ 0.07 mm (static pairs at
    2× hertz) / ≈ 0.28 mm (dynamic-dynamic) — sub-millimetre, confirmed by
    StaticRest_Penetration_IsSubMillimetre. (An earlier g·h/BiasRate ≈ 2.4 mm
    estimate was wrong; spring-deflection view + test agree.)
  - Test updates (deliberate, called out): WorldTests' two free-fall tests
    encoded single-step-per-frame Euler sums — expectations now derived from
    `world.SubStepCount` (1 s fall 4.917 → 4.979 m, closer to continuum 5.0;
    3-step test 9.983 → 9.986 m). Stale slop comments reworded in
    OneWayPlatformTests (4×), CcdTests, CharacterControllerTests (contacts
    no longer use LinearSlop — joints only). All other pinned tolerances
    held unchanged (OneWay 4× Y∈[0.7,0.8], Ccd X∈[8.8,9.05], char-controller
    wall X∈[2.05,2.12], DebugDrawTests).
  - Next: M4f or game-layer work (joint softness / v3 restitution stage are
    the documented soft-contact follow-ups).

- 2026-12-07 (M6 polish + sub-step perf measurement; pushed M4d1–M4e2 after
  rebasing onto the user's README-description commit 1495611):
  - **Perf measured** (the M4e2 design's "measure in Sandbox"): added a
    `--bench` headless harness to Sandbox (`dotnet run --project samples/
    Sandbox -- --bench`) — drives the real scene (no window/GL, Update-only,
    one fixed step timed per iteration; 120 warmup + 600 measured steps per
    config). Mean ms/step at SubStepCount 1/2/4/8 = **0.132 / 0.136 / 0.176 /
    0.256** (Debug build, 52 bodies after tilemap run merging). Default (4)
    ≈ 1% of a 16.6 ms frame; sub-stepping costs +0.04 ms/step over
    single-step; even 8 sub-steps stay ~65× under budget. Numbers recorded in
    DESIGN.md Implementation notes + a comment in Program.cs.
  - **README.md rewritten** (M6): overview, requirements, build/test/run
    commands (fish), sandbox controls + --bench, minimal game example
    (compile-verified in a scratch project against the real API), feature
    inventories, doc pointers. The user's description line is kept verbatim.
    Facts verified while writing: joints have motors but NO limits (v1);
    ImageSharp pinned exact 4.1.4; Camera is pure math (no Update needed
    without a follow target).
  - **DESIGN.md "Risks / open items" reconciled** (status 2026-12-07):
    OpenTK windowing resolved (M4a/M4c5 live-verified), per-tile body
    explosion mitigated (run merging), stack jitter resolved (M4e2),
    ImageSharp pinned. Still open: joint softness, v3 restitution stage,
    M5 visual re-verification.
  - Remaining for M5: user smoke run (`dotnet run --project samples/Sandbox`)
    to verify visuals/behavior on the new M4e2 solver.

## Open follow-ups (post-v1)

- Tiled .tmx import, gamepad input, audio, island sleeping, joint softness
  (TGS for joints — M4e2 did contacts only; joints keep Baumgarte), v3-style
  armed restitution stage (only if bounce feel needs it).