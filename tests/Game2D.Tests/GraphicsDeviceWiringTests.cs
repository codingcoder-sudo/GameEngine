using Physics2D.Math;
using Xunit;

namespace Game2D.Tests;

/// <summary>
/// M4c5: engine &lt;-&gt; graphics wiring. The <c>GraphicsDevice</c> itself needs
/// a GL context (verified by the smoke draw on real hardware), but the
/// engine-side contract is headless-observable: the batch lifecycle around
/// <see cref="Scene.Draw"/> and the <see cref="Game2DEngine.FlushSprites"/>
/// reset behavior.
/// </summary>
public class GraphicsDeviceWiringTests
{
    private static AtlasAsset DummyAtlas()
    {
        var texture = Texture2D.CreateEmpty(2, 2);
        var regions = new TextureAtlas(2, 2);
        regions.AddRegion("r", 0, 0, 2, 2);
        return new AtlasAsset(texture, regions);
    }

    private sealed class EmptyScene : Scene
    {
    }

    /// <summary>Records the batch it was handed and the quad count it started from.</summary>
    private sealed class BatchObserverScene : Scene
    {
        public SpriteBatch? SeenBatch { get; private set; }
        public int QuadsAtDrawStart { get; private set; } = -1;

        public override void Draw()
        {
            SeenBatch = Engine!.SpriteBatch;
            QuadsAtDrawStart = Engine!.SpriteBatch.QuadCount;
        }
    }

    /// <summary>Queues a couple of quads inside Draw.</summary>
    private sealed class DrawingScene : Scene
    {
        public int Queued { get; set; } = 2;
        public SpriteBatch? SeenBatch { get; private set; }

        public override void Draw()
        {
            SeenBatch = Engine!.SpriteBatch;
            var atlas = DummyAtlas();
            for (int i = 0; i < Queued; i++)
                Engine!.SpriteBatch.Draw(atlas.Regions, "r", new Vec2(i * 1f, 0f));
        }
    }

    [Fact]
    public void Graphics_is_null_until_the_window_runs_and_the_batch_is_stable()
    {
        var engine = new Game2DEngine();

        Assert.Null(engine.Graphics);
        Assert.Same(engine.SpriteBatch, engine.SpriteBatch);
    }

    [Fact]
    public void Render_starts_the_scene_with_an_empty_batch()
    {
        var engine = new Game2DEngine();
        var atlas = DummyAtlas();
        engine.SpriteBatch.Draw(atlas.Regions, "r", new Vec2(0f, 0f)); // stale "last frame" quad
        var scene = new BatchObserverScene();
        engine.PushScene(scene);

        engine.Render();

        Assert.Equal(0, scene.QuadsAtDrawStart); // Begin ran before Draw
    }

    [Fact]
    public void Quads_queued_inside_Draw_survive_the_frame_on_the_engine_batch()
    {
        var engine = new Game2DEngine();
        var scene = new DrawingScene { Queued = 2 };
        engine.PushScene(scene);

        engine.Render();

        Assert.Equal(2, engine.SpriteBatch.QuadCount);
        Assert.Same(engine.SpriteBatch, scene.SeenBatch);
    }

    [Fact]
    public void FlushSprites_rejects_null()
    {
        var engine = new Game2DEngine();

        Assert.Throws<ArgumentNullException>(() => engine.FlushSprites(null!));
    }

    [Fact]
    public void FlushSprites_resets_the_batch_even_without_a_GL_context()
    {
        var engine = new Game2DEngine();
        var atlas = DummyAtlas();
        engine.SpriteBatch.Draw(atlas.Regions, "r", new Vec2(0f, 0f));
        engine.SpriteBatch.Draw(atlas.Regions, "r", new Vec2(1f, 0f));
        Assert.Equal(2, engine.SpriteBatch.QuadCount);

        engine.FlushSprites(atlas); // headless: submission skipped, reset still happens

        Assert.Equal(0, engine.SpriteBatch.QuadCount);
    }
}