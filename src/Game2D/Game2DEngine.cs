using Game2D.Graphics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;

namespace Game2D;

/// <summary>
/// The engine shell: an OpenTK window running a fixed-timestep loop over a
/// stack of <see cref="Scene"/>s. Construction is headless-safe; the only
/// GL-dependent entry point is <see cref="Run"/>.
/// <para>
/// Frame structure (per display frame): <see cref="Tick"/> feeds the raw
/// delta to <see cref="Time"/> and runs the top scene's <c>Update</c> as many
/// times as owed at the fixed timestep; <see cref="Render"/> clears and draws
/// the top scene exactly once. Popping the last scene (or
/// <see cref="RequestExit"/>) stops the loop.
/// </para>
/// </summary>
public sealed class Game2DEngine
{
    /// <summary>Window title.</summary>
    public string Title { get; }

    /// <summary>Window width in pixels.</summary>
    public int Width { get; }

    /// <summary>Window height in pixels.</summary>
    public int Height { get; }

    /// <summary>Whether the display waits for vertical blank. Set before <see cref="Run"/>.</summary>
    public bool VSyncEnabled { get; }

    /// <summary>The engine clock.</summary>
    public TimeService Time { get; } = new();

    /// <summary>False once <see cref="RequestExit"/> was called or the last scene popped; stops the run loop.</summary>
    public bool IsRunning { get; private set; } = true;

    /// <summary>Background color cleared each frame (r, g, b in 0..1).</summary>
    public System.Numerics.Vector3 ClearColor { get; set; } = new(0.1f, 0.12f, 0.15f);

    /// <summary>
    /// The engine sprite batch, shared with every scene. The engine clears it
    /// (<see cref="SpriteBatch.Begin"/>) before each <see cref="Render"/> and
    /// the scene draws into it; submit queued quads per texture group with
    /// <see cref="FlushSprites"/>. Available headless too (queues geometry,
    /// submission is skipped without a GL context).
    /// </summary>
    public SpriteBatch SpriteBatch { get; } = new();

    /// <summary>
    /// GL renderers + viewport wrapper. Null until the window's <c>Load</c>
    /// event fires (headless-safe construction); disposed on <c>Unload</c>
    /// while the context is still alive.
    /// </summary>
    public GraphicsDevice? Graphics { get; private set; }

    /// <summary>
    /// Engine-owned input snapshot. Fed from window events during <see cref="Run"/>
    /// (headless callers may drive it directly, e.g. in tests); edge-triggered
    /// state is cleared at the end of every <see cref="Tick"/>.
    /// </summary>
    public InputState Input { get; } = new();

    private readonly Stack<Scene> _scenes = new();
    private GameWindow? _window;

    /// <summary>The scene receiving updates and draws, or null when the stack is empty.</summary>
    public Scene? CurrentScene => _scenes.Count > 0 ? _scenes.Peek() : null;

    /// <summary>Number of scenes currently stacked.</summary>
    public int SceneCount => _scenes.Count;

    public Game2DEngine(string title = "Game2D", int width = 1280, int height = 720, bool vsync = true)
    {
        Title = title;
        Width = width;
        Height = height;
        VSyncEnabled = vsync;
    }

    // --- Scene stack ---

    /// <summary>Push a scene on top; it becomes current and gets <see cref="Scene.OnEnter"/>.</summary>
    public void PushScene(Scene scene)
    {
        scene.Engine = this;
        _scenes.Push(scene);
        scene.OnEnter();
    }

    /// <summary>Pop the top scene. Popping the last scene ends the run loop.</summary>
    public void PopScene()
    {
        if (_scenes.Count == 0)
        {
            RequestExit();
            return;
        }

        RemoveTop();
        if (_scenes.Count == 0) RequestExit();
    }

    /// <summary>Replace the top scene (e.g. level transitions without growing the stack).</summary>
    public void ChangeScene(Scene scene)
    {
        if (_scenes.Count > 0) RemoveTop();
        PushScene(scene);
    }

    private void RemoveTop()
    {
        var top = _scenes.Pop();
        top.OnExit();
        top.Engine = null;
    }

    // --- Frame phases (headless-safe) ---

    /// <summary>
    /// Fixed-update phase: feed the raw frame delta (s) to <see cref="Time"/>
    /// and run the top scene's update the owed number of times. Input edges
    /// are cleared once at the end, after every fixed step has read them.
    /// </summary>
    public void Tick(float rawDelta)
    {
        Time.Update(rawDelta);
        var scene = CurrentScene;
        if (scene is not null)
        {
            for (int i = 0; i < Time.StepsThisFrame; i++)
                scene.Update(Time.FixedDeltaTime);
        }

        Input.EndFrame();
    }

    /// <summary>
    /// Draw phase: clear (when windowed), then run the top scene's
    /// <see cref="Scene.Draw"/> inside a batch Begin/End window. The scene
    /// queues quads into <see cref="SpriteBatch"/> and submits each texture
    /// group with <see cref="FlushSprites"/>.
    /// </summary>
    public void Render()
    {
        Graphics?.Clear(ClearColor);
        SpriteBatch.Begin();
        CurrentScene?.Draw();
        SpriteBatch.End();
    }

    /// <summary>
    /// Submit every quad queued so far in <see cref="SpriteBatch"/> using the
    /// atlas's texture (one GL draw call), then reset the batch so the caller
    /// can queue the next texture group. Headless-safe: without a GL context
    /// the submission is skipped, the reset still happens.
    /// </summary>
    public void FlushSprites(AtlasAsset atlas)
    {
        ArgumentNullException.ThrowIfNull(atlas);

        if (SpriteBatch.QuadCount > 0)
            Graphics?.DrawSprites(atlas.Texture, SpriteBatch);

        SpriteBatch.Begin(); // reset for the next texture group
    }

    /// <summary>Ask the run loop to stop. Safe to call from any scene or callback.</summary>
    public void RequestExit() => IsRunning = false;

    // --- Windowed entry point (the only GL-dependent method) ---

    /// <summary>
    /// Create the window and run until <see cref="RequestExit"/> or the last
    /// scene is popped. Blocks until the window closes.
    /// </summary>
    public void Run()
    {
        var gameSettings = new GameWindowSettings
        {
            // Updates and renders run as fast as the scheduler allows; the
            // fixed-timestep accumulator in TimeService absorbs the rate, and
            // vsync (below) paces the actual presentation.
            UpdateFrequency = 0,
        };
        var windowSettings = new NativeWindowSettings
        {
            ClientSize = new OpenTK.Mathematics.Vector2i(Width, Height),
            Title = Title,
            API = ContextAPI.OpenGL,
            APIVersion = new Version(3, 3),
            Profile = ContextProfile.Core,
            Flags = ContextFlags.Debug,
            Vsync = VSyncEnabled ? VSyncMode.On : VSyncMode.Off,
        };

        using var window = new GameWindow(gameSettings, windowSettings);
        _window = window;

        // GL resources live with the context: create on Load (context current,
        // before the first frame), dispose on Unload (context still alive).
        window.Load += () =>
        {
            Graphics = new GraphicsDevice(window.ClientSize.X, window.ClientSize.Y);
        };
        window.Unload += () =>
        {
            Graphics?.Dispose();
            Graphics = null;
        };
        window.Resize += args =>
        {
            Graphics?.SetViewport(args.Size.X, args.Size.Y);
        };

        // Input events (verified on OpenTK 4.9.4): all are Action<T> with
        // KeyboardKeyEventArgs / MouseButtonEventArgs / MouseMoveEventArgs /
        // MouseWheelEventArgs. Unmapped keys/buttons are ignored; GLFW key
        // repeat re-reports held state, which InputState absorbs as a no-op.
        window.KeyDown += args =>
        {
            if (OpenTKInputMapper.MapKey(args.Key) is { } key)
                Input.SetKeyHeld(key, true);
        };
        window.KeyUp += args =>
        {
            if (OpenTKInputMapper.MapKey(args.Key) is { } key)
                Input.SetKeyHeld(key, false);
        };
        window.MouseDown += args =>
        {
            if (OpenTKInputMapper.MapMouseButton(args.Button) is { } button)
                Input.SetMouseButtonDown(button, true);
        };
        window.MouseUp += args =>
        {
            if (OpenTKInputMapper.MapMouseButton(args.Button) is { } button)
                Input.SetMouseButtonDown(button, false);
        };
        window.MouseMove += args =>
        {
            Input.SetMousePosition(new Physics2D.Math.Vec2(args.Position.X, args.Position.Y));
        };
        window.MouseWheel += args =>
        {
            Input.AddWheelDelta(args.OffsetY);
        };

        window.UpdateFrame += args =>
        {
            Tick((float)args.Time);
            if (!IsRunning) window.Close();
        };
        window.RenderFrame += _ =>
        {
            Render();
            window.SwapBuffers();
        };

        window.Run();
        _window = null;
    }
}