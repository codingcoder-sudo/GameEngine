# GameEngine
A 2D C# game library and game engine.

A from-scratch 2D engine stack in three layers, built for developing pixel-art
2D games:

- **Physics2D** (`src/Physics2D`) — a dependency-free 2D rigid-body physics
  library. Meters, Y-up, fixed 60 Hz timestep.
- **Game2D** (`src/Game2D`) — the game framework layer: window, fixed-timestep
  loop, scenes, sprites, tilemap rendering, camera, input, debug draw.
  OpenGL 3.3 core via OpenTK; PNG assets via ImageSharp.
- **Sandbox** (`samples/Sandbox`) — a demo game exercising everything
  (platformer movement, mouse-draggable crates, tilemap level).

Dependency direction: `Sandbox → Game2D → Physics2D`. Physics2D never
references Game2D, and can be used standalone (it has no dependencies at all).

## Requirements

- .NET 8 SDK (the repo targets `net8.0`; developed with SDK 10).
- For the windowed parts: Linux with an OpenGL 3.3 core context (OpenTK 4.9.4
  on GLFW; X11 or XWayland). Physics2D and the full test suite run headless.

## Build and test

From the repo root:

```fish
dotnet build PhysicsEngine.slnx      # build everything
dotnet test PhysicsEngine.slnx       # 439 headless xUnit tests (223 Physics2D + 216 Game2D)
```

## Run the sandbox demo

```fish
dotnet run --project samples/Sandbox
```

> **Wayland + locale note (this machine):** the default `en_IN` locale crashes
> GLFW's XKB init (`Failed to create XKB compose table`). Run as
> `env LC_ALL=en_IN.utf8 dotnet run --project samples/Sandbox`, or set
> `LANG=en_IN.UTF-8` in your shell (both verified 2026-12-07; the locale is
> already installed, no system change needed).

Controls: **A/D** move · **Space** jump · **LMB** drag crates (release to
fling) · **F1** physics debug draw · **ESC** quit.

The scene has a tilemap level (ground, one-way platforms, a step pillar), a
character-controller player with smoothed camera follow, and a crate pyramid
plus loose crates you can grab and throw.

For a headless physics benchmark (no window, no GL) that times the real scene
across `SubStepCount` settings:

```fish
dotnet run --project samples/Sandbox -- --bench
```

## Building a game on top

Reference `Game2D` from your project (it brings Physics2D transitively):

```xml
<ProjectReference Include="path/to/src/Game2D/Game2D.csproj" />
```

A game is a `Game2DEngine` plus a stack of `Scene`s. Minimal working example
— a crate falling onto static ground (verified against the current API):

```csharp
using Game2D;
using Physics2D;
using Physics2D.Math;
using Physics2D.Shapes;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

var engine = new Game2DEngine("My First Game", 960, 540);
engine.PushScene(new DemoScene());
engine.Run();

file sealed class DemoScene : Scene
{
    private readonly World _world = new() { Gravity = new Vec2(0, -9.81f) };
    private readonly Camera _camera = new();
    private Body _crate = null!;
    private AtlasAsset _atlas = null!;

    public override void OnEnter()
    {
        _camera.ViewportWidth = Engine!.Width;
        _camera.ViewportHeight = Engine!.Height;
        _camera.PixelsPerMeter = _world.PixelsPerMeter; // keep camera and world in sync
        _camera.Position = new Vec2(0, 2);

        var ground = _world.CreateBody(BodyType.Static);
        ground.CreateFixture(BoxShape.Create(new Vec2(20f, 0.5f))); // 40 x 1 m box
        ground.SetTransform(new Vec2(0, -0.5f), 0f);                // top surface at y = 0

        _crate = _world.CreateBody(BodyType.Dynamic);
        _crate.CreateFixture(BoxShape.Create(new Vec2(0.5f, 0.5f)));
        _crate.SetTransform(new Vec2(0, 6f), 0f);

        _atlas = TextureAtlasLoader.FromStream(SolidPng(224, 132, 62),
            atlas => atlas.AddRegion("crate", 0, 0, 32, 32));
    }

    public override void Update(float dt)
    {
        if (Engine!.Input.WasPressed(GameKey.Escape)) Engine.RequestExit();
        _world.Step(dt);
    }

    public override void Draw()
    {
        // Quads go into the engine-owned batch; Draw takes the sprite's
        // top-left corner in world meters. One FlushSprites per texture.
        Engine!.SpriteBatch.Draw(_atlas.Regions, "crate",
            new Vec2(_crate.Position.X - 0.5f, _crate.Position.Y - 0.5f),
            new Vec2(1f, 1f),
            rotationRadians: _crate.Angle,
            camera: _camera);
        Engine.FlushSprites(_atlas);
    }

    private static Stream SolidPng(byte r, byte g, byte b)
    {
        using Image<Rgba32> img = new(32, 32);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
                img[x, y] = new Rgba32(r, g, b, 255);
        MemoryStream ms = new();
        img.SaveAsPng(ms);
        ms.Position = 0;
        return ms;
    }
}
```

`samples/Sandbox/Program.cs` is the complete reference: tilemaps, character
controller, camera follow, mouse grabbing, debug draw, procedural sprites.

## Physics2D features

- Rigid bodies (dynamic/static/kinematic), fixtures, box/circle/polygon shapes
- Spatial-hash broadphase; SAT narrowphase with contact manifolds and features
- TGS-soft contact solver: sub-stepped spring–damper constraints, warm
  starting, folded restitution, per-sub-step relax pass (see DESIGN.md "M4e2")
- CCD: time-of-impact sweeps for fast bodies (no tunneling)
- Joints: distance, revolute, prismatic (revolute/prismatic have optional
  motors; joint limits are not implemented in v1)
- Raycasts, contact events, sensors, one-way platforms
- Tilemaps with run-merged static bodies
- Character controller (run/jump/step-up, grounded queries)
- Per-body sleeping; debug draw data (lines/circles) for any renderer

## Game2D features

- `Game2DEngine`: OpenTK window, fixed-timestep accumulator, scene stack
- `Scene` / `Entity` / components with headless-testable update phases
- Sprite batch (tint/rotation/scale), texture atlases, sprite animation clips
- Tilemap renderer with camera culling; pixel-snap option for crisp pixel art
- Camera (world↔screen, follow smoothing, zoom)
- Engine-agnostic input snapshot (held/pressed/released keys, mouse, wheel)
- `MouseGrab`: velocity-steering drag-and-fling for dynamic bodies
- Physics debug draw renderer (GL lines)

## Documentation

- `DESIGN.md` — the full design, milestone history, and implementation notes.
- `MEMORY_BANK.md` — decisions, environment facts, and troubleshooting log.

## Notes

- Debug builds print a SixLabors.ImageSharp license warning; it is pre-existing
  and harmless for Debug. Release builds require a valid ImageSharp license key.
- `Directory.Build.props` suppresses the .NET SDK 10 implicit SourceLink import
  (its Git target cannot read this repo's SHA-256 object format).