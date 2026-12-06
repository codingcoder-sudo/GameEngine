using Game2D;
using Physics2D;
using Physics2D.Math;
using Physics2D.Shapes;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

// M4c5 smoke test: the full M4c render path on real hardware — procedural
// sprite atlas (ImageSharp -> Texture2D -> GL upload on first draw), tilemap
// quads through the engine SpriteBatch, dynamic crate sprites, and physics
// debug-draw lines on top. Crates fall onto the tilemap and come to rest.
// Close the window to exit.
var engine = new Game2DEngine("Physics Engine - M4c5 Smoke", 960, 540);
engine.PushScene(new SmokeScene());

engine.Run();

Console.WriteLine($"Simulated {engine.Time.Elapsed:F1}s of game time before exit.");

file sealed class SmokeScene : Scene
{
    private const float CrateHalf = 0.4f;   // meters
    private const float CrateSize = CrateHalf * 2f;

    private readonly World _world = new();
    private readonly Camera _camera = new() { Position = new Vec2(15f, 5f) };
    private readonly TileMap _map = new(30, 10, 1f);
    private readonly List<Body> _crates = new();
    private AtlasAsset? _atlas;
    private TilemapRenderer? _tileRenderer;
    private float _spawnTimer;
    private int _cratesSpawned;

    public override void OnEnter()
    {
        _world.DebugDrawEnabled = true;

        // Camera viewport matches the window; PixelsPerMeter matches the world.
        _camera.ViewportWidth = Engine!.Width;
        _camera.ViewportHeight = Engine!.Height;
        _camera.PixelsPerMeter = _world.PixelsPerMeter;

        // Ground row + a few one-way platforms at different heights.
        _map.FillRect(0, 0, _map.Width, 1, TileType.Solid);
        _map.FillRect(4, 4, 6, 1, TileType.OneWay);
        _map.FillRect(14, 6, 6, 1, TileType.OneWay);
        _map.FillRect(24, 3, 5, 1, TileType.OneWay);
        _map.BuildBodies(_world, new Vec2(0f, 0f));

        _atlas = TextureAtlasLoader.FromStream(BuildAtlasPng(), atlas =>
        {
            atlas.AddRegion("solid", 0, 0, 32, 32);
            atlas.AddRegion("platform", 32, 0, 32, 32);
            atlas.AddRegion("crate", 64, 0, 32, 32);
        });
        _tileRenderer = new TilemapRenderer(_map, new Vec2(0f, 0f), _atlas.Regions);
    }

    public override void Update(float dt)
    {
        _world.Step(dt);

        // Drop a crate every 1.5 s, up to 4, alternating above the platforms.
        _spawnTimer += dt;
        if (_spawnTimer >= 1.5f && _cratesSpawned < 4)
        {
            _spawnTimer = 0f;
            float x = _cratesSpawned % 2 == 0 ? 7f : 17f;
            float y = 13f;
            var body = _world.CreateBody(BodyType.Dynamic);
            body.CreateFixture(BoxShape.Create(new Vec2(CrateHalf, CrateHalf)));
            body.SetTransform(new Vec2(x, y), 0f);
            _crates.Add(body);
            _cratesSpawned++;
        }
    }

    public override void Draw()
    {
        var engine = Engine!;
        AtlasAsset atlas = _atlas!; // set in OnEnter, always non-null by Draw time

        // 1) Sprite geometry: tilemap + crates, then submit as one texture group.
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
        engine.FlushSprites(atlas);

        // 2) Debug lines on top, straight to GL (not batched).
        engine.Graphics?.DebugDraw.Draw(_world.DebugDraw, _camera, _camera.ViewportWidth, _camera.ViewportHeight);
    }

    public override void OnExit()
    {
        _atlas?.Dispose();
    }

    /// <summary>Builds a 96x32 sprite sheet in memory: solid / platform / crate.</summary>
    private static Stream BuildAtlasPng()
    {
        using Image<Rgba32> image = new(96, 32);

        void Fill(int x0, Rgba32 color)
        {
            for (int y = 0; y < 32; y++)
                for (int x = x0; x < x0 + 32; x++)
                    image[x, y] = color;
        }

        void Border(int x0, Rgba32 color)
        {
            for (int i = 0; i < 32; i++)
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

        MemoryStream ms = new();
        image.SaveAsPng(ms);
        ms.Position = 0;
        return ms;
    }
}