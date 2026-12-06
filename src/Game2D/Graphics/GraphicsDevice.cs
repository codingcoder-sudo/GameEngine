using OpenTK.Graphics.OpenGL;

namespace Game2D.Graphics;

/// <summary>
/// The GL-context wrapper owned by <see cref="Game2DEngine"/>: owns the
/// sprite and debug-draw renderers, tracks the viewport, and performs the
/// per-frame clear. Constructed on the window's <c>Load</c> event (GL context
/// current) and disposed on <c>Unload</c> (context still alive) by the engine.
/// <para>
/// Thin by design: shader compile/link lives in <see cref="GlProgram"/>, and
/// each renderer owns its own pipeline state. This type only glues viewport,
/// clear, and the two draw paths together.
/// </para>
/// </summary>
public sealed class GraphicsDevice : IDisposable
{
    /// <summary>Sprite renderer (one Draw call = one texture).</summary>
    public GlSpriteRenderer Sprites { get; }

    /// <summary>Physics debug-draw renderer (lines from <c>World.DebugDraw</c>).</summary>
    public DebugDrawRenderer DebugDraw { get; }

    /// <summary>Current viewport width in pixels.</summary>
    public int ViewportWidth { get; private set; }

    /// <summary>Current viewport height in pixels.</summary>
    public int ViewportHeight { get; private set; }

    private bool _disposed;

    public GraphicsDevice(int viewportWidth, int viewportHeight)
    {
        Sprites = new GlSpriteRenderer();
        DebugDraw = new DebugDrawRenderer();
        SetViewport(viewportWidth, viewportHeight);
    }

    /// <summary>Set the GL viewport and remember the size for renderers.</summary>
    public void SetViewport(int width, int height)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

        ViewportWidth = width;
        ViewportHeight = height;
        GL.Viewport(0, 0, width, height);
    }

    /// <summary>Clear the color buffer with the given RGB color (components 0..1).</summary>
    public void Clear(System.Numerics.Vector3 rgb)
    {
        GL.ClearColor(rgb.X, rgb.Y, rgb.Z, 1f);
        GL.Clear(ClearBufferMask.ColorBufferBit);
    }

    /// <summary>
    /// Submit all quads currently queued in <paramref name="batch"/> using
    /// <paramref name="texture"/>. One call = one texture: the caller must
    /// group its draws per atlas (and reset the batch between groups via
    /// <see cref="Game2DEngine.FlushSprites"/>).
    /// </summary>
    public void DrawSprites(Texture2D texture, SpriteBatch batch)
    {
        Sprites.Draw(texture, batch, ViewportWidth, ViewportHeight);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Sprites.Dispose();
        DebugDraw.Dispose();
    }
}