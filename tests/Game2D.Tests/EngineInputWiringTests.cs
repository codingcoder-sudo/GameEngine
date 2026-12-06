namespace Game2D.Tests;

/// <summary>
/// The engine owns an <see cref="InputState"/>, feeds it from window events
/// (verified on hardware), and clears edge-triggered state exactly once per
/// frame — at the end of <see cref="Game2DEngine.Tick"/>, after every fixed
/// step's scene update has had its read.
/// </summary>
public class EngineInputWiringTests
{
    [Fact]
    public void Input_IsAvailableWithoutARun()
    {
        var engine = new Game2DEngine();
        Assert.NotNull(engine.Input);
    }

    [Fact]
    public void Tick_RunsSceneUpdatesBeforeClearingInputEdges()
    {
        var engine = new Game2DEngine();
        var scene = new InputRecordingScene();
        engine.PushScene(scene);

        engine.Input.SetKeyHeld(GameKey.Space, true);
        engine.Input.SetMouseButtonDown(MouseButton.Left, true);
        engine.Input.AddWheelDelta(3f);

        engine.Tick(1f / 60f);

        // The scene saw the edges during its update...
        Assert.True(scene.SawSpacePressed);
        Assert.True(scene.SawLeftMousePressed);
        Assert.Equal(3f, scene.WheelDeltaSeen);

        // ...and they are cleared afterwards; held state and mouse position survive.
        Assert.False(engine.Input.WasPressed(GameKey.Space));
        Assert.False(engine.Input.WasMousePressed(MouseButton.Left));
        Assert.Equal(0f, engine.Input.WheelDelta);
        Assert.True(engine.Input.IsHeld(GameKey.Space));
        Assert.True(engine.Input.IsMouseDown(MouseButton.Left));
    }

    [Fact]
    public void Tick_ClearsInputEdges_EvenWithNoScene()
    {
        var engine = new Game2DEngine();
        engine.Input.SetKeyHeld(GameKey.A, true);

        engine.Tick(1f / 60f);

        Assert.False(engine.Input.WasPressed(GameKey.A));
        Assert.True(engine.Input.IsHeld(GameKey.A));
    }

    private sealed class InputRecordingScene : Scene
    {
        public bool SawSpacePressed;
        public bool SawLeftMousePressed;
        public float WheelDeltaSeen;

        public override void Update(float dt)
        {
            var input = Engine!.Input;
            SawSpacePressed |= input.WasPressed(GameKey.Space);
            SawLeftMousePressed |= input.WasMousePressed(MouseButton.Left);
            WheelDeltaSeen = input.WheelDelta;
        }
    }
}