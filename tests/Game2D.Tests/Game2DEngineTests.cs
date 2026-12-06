using Xunit;

namespace Game2D.Tests;

/// <summary>
/// The engine shell is headless-testable: construction creates no window,
/// Tick() runs the fixed-update phase, Render() runs the draw phase, and
/// Run() (windowed) is the only GL-dependent entry point. These tests drive
/// Tick/Render directly.
/// </summary>
public class Game2DEngineTests
{
    private sealed class RecordingScene : Scene
    {
        public List<float> Updates { get; } = new();
        public int DrawCount { get; private set; }
        public int EnterCount { get; private set; }
        public int ExitCount { get; private set; }

        public override void Update(float dt) => Updates.Add(dt);
        public override void Draw() => DrawCount++;
        public override void OnEnter() => EnterCount++;
        public override void OnExit() => ExitCount++;
    }

    private static readonly float Fdt = 1f / 60f;

    [Fact]
    public void Engine_starts_running_with_no_scenes()
    {
        var engine = new Game2DEngine();
        Assert.True(engine.IsRunning);
        Assert.Null(engine.CurrentScene);
        Assert.Equal(0, engine.SceneCount);
    }

    [Fact]
    public void PushScene_makes_it_current_and_activates_it()
    {
        var engine = new Game2DEngine();
        var scene = new RecordingScene();

        engine.PushScene(scene);

        Assert.Same(scene, engine.CurrentScene);
        Assert.Equal(1, engine.SceneCount);
        Assert.Same(engine, scene.Engine);
        Assert.Equal(1, scene.EnterCount);
    }

    [Fact]
    public void Only_the_top_scene_updates()
    {
        var engine = new Game2DEngine();
        var bottom = new RecordingScene();
        var top = new RecordingScene();
        engine.PushScene(bottom);
        engine.PushScene(top);

        engine.Tick(Fdt);

        Assert.Single(top.Updates);
        Assert.Empty(bottom.Updates);
    }

    [Fact]
    public void Fixed_updates_run_multiple_times_per_frame_with_the_fixed_delta()
    {
        var engine = new Game2DEngine();
        var scene = new RecordingScene();
        engine.PushScene(scene);

        engine.Tick(2f / 60f); // one frame at 30 fps: two owed steps

        Assert.Equal(2, scene.Updates.Count);
        Assert.All(scene.Updates, dt => Assert.Equal(Fdt, dt, 4));
    }

    [Fact]
    public void Render_draws_once_per_frame_regardless_of_step_count()
    {
        var engine = new Game2DEngine();
        var scene = new RecordingScene();
        engine.PushScene(scene);

        engine.Tick(2f / 60f);
        engine.Render();

        Assert.Equal(1, scene.DrawCount);
    }

    [Fact]
    public void PopScene_deactivates_the_top_and_returns_to_the_previous()
    {
        var engine = new Game2DEngine();
        var bottom = new RecordingScene();
        var top = new RecordingScene();
        engine.PushScene(bottom);
        engine.PushScene(top);

        engine.PopScene();

        Assert.Same(bottom, engine.CurrentScene);
        Assert.Equal(1, engine.SceneCount);
        Assert.Equal(1, top.ExitCount);
    }

    [Fact]
    public void Popping_the_last_scene_exits_the_engine()
    {
        var engine = new Game2DEngine();
        engine.PushScene(new RecordingScene());

        engine.PopScene();

        Assert.False(engine.IsRunning);
        Assert.Null(engine.CurrentScene);
        Assert.Equal(0, engine.SceneCount);
    }

    [Fact]
    public void ChangeScene_replaces_the_top_in_place()
    {
        var engine = new Game2DEngine();
        var bottom = new RecordingScene();
        var oldTop = new RecordingScene();
        var newTop = new RecordingScene();
        engine.PushScene(bottom);
        engine.PushScene(oldTop);

        engine.ChangeScene(newTop);

        Assert.Same(newTop, engine.CurrentScene);
        Assert.Equal(2, engine.SceneCount);
        Assert.Equal(1, oldTop.ExitCount);
        Assert.Equal(1, newTop.EnterCount);
        Assert.Same(engine, newTop.Engine);
    }

    [Fact]
    public void Tick_advances_engine_time_by_the_clamped_delta()
    {
        var engine = new Game2DEngine();
        engine.Tick(0.1f);
        engine.Tick(0.1f);
        Assert.Equal(0.2f, engine.Time.Elapsed, 4);
    }

    [Fact]
    public void Ticking_with_no_scene_does_not_throw()
    {
        var engine = new Game2DEngine();
        engine.Tick(Fdt);
        engine.Render();
        Assert.True(engine.IsRunning);
    }
}