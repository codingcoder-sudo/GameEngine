using System.Diagnostics;
using Game2D;
using Physics2D;
using Physics2D.Math;
using Physics2D.Shapes;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

// M4d3 capstone: every subsystem in one scene — CharacterController platformer
// movement (A/D + Space), smoothed camera follow, mouse-draggable crates
// (MouseGrab, LMB), a tilemap level with one-way platforms and a step pillar,
// F1 physics debug toggle and ESC exit. Run headless-safe; needs a GPU for Run().
//
// Controls: A/D move · Space jump · LMB drag crates · F1 debug draw · ESC quit

Console.WriteLine("Controls: A/D move | Space jump | LMB drag crates | F1 physics debug | ESC quit");

// Headless physics bench (M4e2 design: "measure in Sandbox"): drives the real
// scene with no window and no GL — Update only, one fixed step per iteration —
// and reports per-step cost across SubStepCount settings.
// Usage: dotnet run --project samples/Sandbox -- --bench
if (args.Contains("--bench"))
{
    RunBench();
    return;
}

var engine = new Game2DEngine("Physics Engine - M4d3 Sandbox", 1280, 720);
engine.PushScene(new SandboxScene());

engine.Run();

Console.WriteLine($"Simulated {engine.Time.Elapsed:F1}s of game time before exit.");

static void RunBench()
{
    const int WarmupSteps = 120;
    const int MeasuredSteps = 600; // 10 s of sim time per config
    int[] subStepConfigs = { 1, 2, 4, 8 };

    Console.WriteLine("Headless physics bench: real Sandbox scene, no window/GL, Update-only.");
    Console.WriteLine($"Warmup {WarmupSteps} steps, then {MeasuredSteps} measured steps per config.");

    foreach (int subSteps in subStepConfigs)
    {
        var engine = new Game2DEngine("bench", 1280, 720);
        var scene = new SandboxScene();
        engine.PushScene(scene);
        scene.World.SubStepCount = subSteps;

        float dt = scene.World.FixedTimeStep;
        for (int i = 0; i < WarmupSteps; i++) scene.Update(dt);

        double[] ms = new double[MeasuredSteps];
        for (int i = 0; i < MeasuredSteps; i++)
        {
            long t0 = Stopwatch.GetTimestamp();
            scene.Update(dt);
            ms[i] = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        }

        Array.Sort(ms);
        Console.WriteLine(
            $"SubStepCount {subSteps}: mean {ms.Average():F3} ms | median {ms[MeasuredSteps / 2]:F3} | " +
            $"p99 {ms[(int)(MeasuredSteps * 0.99)]:F3} | min {ms[0]:F3} | max {ms[^1]:F3} " +
            $"({scene.World.Bodies.Count} bodies)");
    }

    // Measured 2026-12-07 (Debug build, Ryzen 5 5600X, 52 bodies after
    // tilemap run merging): mean ms/step 1 -> 0.132, 2 -> 0.136,
    // 4 -> 0.176, 8 -> 0.256. The default (4) spends ~1% of a 16.6 ms
    // frame on physics; even 8 substeps stay ~65x under budget. Debug is
    // the conservative (slow) direction. Note: SubStepCount 1 also clamps
    // ContactHertz (v3 order: min(hertz, 0.125/h)), so its behavior differs,
    // not just speed.
}

file sealed class SandboxScene : Scene
{
    private const float CrateHalf = 0.4f;      // meters
    private const float CrateSize = CrateHalf * 2f;
    private const float RunSpeed = 6f;         // m/s horizontal
    private const float JumpSpeed = 8.5f;      // m/s vertical (~3.7 m apex at g = 9.81)
    private const float PlayerWidth = 0.8f;    // matches CharacterControllerDef defaults
    private const float PlayerHeight = 1.8f;

    private readonly World _world = new();
    private readonly Camera _camera = new();
    private readonly TileMap _map = new(80, 20, 1f);
    private readonly List<Body> _crates = new();
    private readonly MouseGrab _grab = new();

    private CharacterController _player = null!;
    private AtlasAsset? _atlas;
    private TilemapRenderer? _tileRenderer;

    /// <summary>Bench hook: the scene's world (used by the --bench harness).</summary>
    internal World World => _world;

    public override void OnEnter()
    {
        _camera.ViewportWidth = Engine!.Width;
        _camera.ViewportHeight = Engine!.Height;
        _camera.PixelsPerMeter = _world.PixelsPerMeter;

        // Level: ground row, end walls, one-way platforms, a 1 m solid pillar
        // (jump over it) and a crate pyramid to drag around.
        _map.FillRect(0, 0, _map.Width, 1, TileType.Solid);          // ground
        _map.FillRect(0, 0, 1, _map.Height, TileType.Solid);         // left wall
        _map.FillRect(_map.Width - 1, 0, 1, _map.Height, TileType.Solid); // right wall
        _map.FillRect(10, 3, 8, 1, TileType.OneWay);   // tops at y = 4 / 7 / 4:
        _map.FillRect(24, 6, 6, 1, TileType.OneWay);   // each ~3 m above the one
        _map.FillRect(34, 3, 4, 1, TileType.OneWay);   // before it (jump apex ~3.7 m)
        _map.FillRect(44, 1, 2, 1, TileType.Solid);                  // step pillar
        _map.BuildBodies(_world, new Vec2(0f, 0f));

        // Player: dynamic body; the controller auto-creates its 0.8 x 1.8 box
        // fixture and locks rotation.
        var playerBody = _world.CreateBody(BodyType.Dynamic);
        playerBody.SetTransform(new Vec2(4f, 2f), 0f);
        _player = new CharacterController(_world, playerBody);

        // Crate pyramid at x ~ 56 plus a couple of loose crates on platforms.
        SpawnCrate(56f, 1.5f);
        SpawnCrate(55.2f, 1.5f);
        SpawnCrate(56.8f, 1.5f);
        SpawnCrate(56f, 2.35f);
        SpawnCrate(55.2f, 2.35f);
        SpawnCrate(56f, 3.2f);
        SpawnCrate(13f, 4.6f);   // on the first one-way platform (top y = 4)
        SpawnCrate(27f, 7.6f);   // on the second (top y = 7)

        _atlas = TextureAtlasLoader.FromStream(BuildAtlasPng(), atlas =>
        {
            atlas.AddRegion("solid", 0, 0, 32, 32);
            atlas.AddRegion("platform", 32, 0, 32, 32);
            atlas.AddRegion("crate", 64, 0, 32, 32);
            atlas.AddRegion("player", 96, 0, 32, 32);
        });
        _tileRenderer = new TilemapRenderer(_map, new Vec2(0f, 0f), _atlas.Regions);

        // Camera follows the player with gentle smoothing, biased slightly up.
        _camera.Target = _player.Body.Position;
        _camera.SmoothTime = 0.12f;
        _camera.Position = _player.Body.Position + new Vec2(0f, 0.5f);
    }

    public override void Update(float dt)
    {
        var input = Engine!.Input;

        // Global keys.
        if (input.WasPressed(GameKey.F1)) _world.DebugDrawEnabled = !_world.DebugDrawEnabled;
        if (input.WasPressed(GameKey.Escape)) Engine.RequestExit();

        // Character: direct horizontal velocity from A/D, jump gated on ground.
        float moveX = 0f;
        if (input.IsHeld(GameKey.A)) moveX -= RunSpeed;
        if (input.IsHeld(GameKey.D)) moveX += RunSpeed;
        // Move BEFORE Jump: Move refreshes IsGrounded from the current step's
        // contacts. Calling Jump first reads the previous frame's grounding,
        // which drops a Space press on the frame right after landing.
        _player.Move(new Vec2(moveX, 0f));
        if (input.WasPressed(GameKey.Space)) _player.Jump(JumpSpeed);

        // Mouse grab: press to grab the first grabbable body under the cursor,
        // release to let go (velocity preserved = fling). Steer once per fixed
        // step, before the world steps.
        Vec2 cursorWorld = _camera.ScreenToWorld(input.MousePosition);
        if (input.WasMousePressed(MouseButton.Left)) _grab.TryGrab(_world, cursorWorld);
        if (input.WasMouseReleased(MouseButton.Left)) _grab.Release();
        if (_grab.IsGrabbing) _grab.Update(cursorWorld);

        _world.Step(dt);

        // Camera follows the live player position (plus the upward bias).
        _camera.Target = _player.Body.Position + new Vec2(0f, 0.5f);
        _camera.Update(dt);
    }

    public override void Draw()
    {
        var engine = Engine!;
        AtlasAsset atlas = _atlas!; // set in OnEnter, always non-null by Draw time

        _tileRenderer!.Draw(engine.SpriteBatch, _camera);
        foreach (Body crate in _crates)
        {
            engine.SpriteBatch.Draw(
                atlas.Regions,
                "crate",
                new Vec2(crate.Position.X - CrateHalf, crate.Position.Y - CrateHalf), // top-left
                new Vec2(CrateSize, CrateSize),
                rotationRadians: crate.Angle,
                camera: _camera);
        }

        // Player sprite: stretched square region to the 0.8 x 1.8 box.
        var pos = _player.Body.Position;
        engine.SpriteBatch.Draw(
            atlas.Regions,
            "player",
            new Vec2(pos.X - PlayerWidth * 0.5f, pos.Y - PlayerHeight * 0.5f), // top-left
            new Vec2(PlayerWidth, PlayerHeight),
            camera: _camera);

        engine.FlushSprites(atlas);

        if (_world.DebugDrawEnabled)
            engine.Graphics?.DebugDraw.Draw(_world.DebugDraw, _camera, _camera.ViewportWidth, _camera.ViewportHeight);
    }

    public override void OnExit()
    {
        _atlas?.Dispose();
    }

    private void SpawnCrate(float x, float y)
    {
        var body = _world.CreateBody(BodyType.Dynamic);
        body.CreateFixture(BoxShape.Create(new Vec2(CrateHalf, CrateHalf)));
        body.SetTransform(new Vec2(x, y), 0f);
        _crates.Add(body);
    }

    /// <summary>Builds a 128x32 sprite sheet in memory: solid / platform / crate / player.</summary>
    private static Stream BuildAtlasPng()
    {
        using Image<Rgba32> image = new(128, 32);

        void Fill(int x0, Rgba32 color)
        {
            for (int y = 0; y < 32; y++)
                for (int x = x0; x < x0 + 32; x++)
                    image[x, y] = color;
        }

        void Border(int x0, Rgba32 color)
        {
            for (int i = 32; i-- > 0;)
            {
                image[x0 + i, 0] = color;
                image[x0 + i, 31] = color;
                image[x0, i] = color;
                image[x0 + 31, i] = color;
            }
        }

        // Solid: stone gray with dark border.
        Fill(0, new Rgba32(120, 116, 112, 255));
        Border(0, new Rgba32(70, 68, 66, 255));

        // Platform: grass green with a light top edge.
        Fill(32, new Rgba32(76, 140, 66, 255));
        for (int x = 32; x < 64; x++)
            for (int y = 28; y < 32; y++)
                image[x, y] = new Rgba32(120, 190, 100, 255);

        // Crate: warm wood orange with dark border.
        Fill(64, new Rgba32(196, 132, 62, 255));
        Border(64, new Rgba32(110, 70, 30, 255));

        // Player: cool blue with a darker outline.
        Fill(96, new Rgba32(86, 128, 196, 255));
        Border(96, new Rgba32(46, 70, 120, 255));

        MemoryStream ms = new();
        image.SaveAsPng(ms);
        ms.Position = 0;
        return ms;
    }
}