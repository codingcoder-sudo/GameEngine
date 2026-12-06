using Physics2D.Math;

namespace Game2D;

/// <summary>
/// Viewport camera: maps world space (meters, Y-up — the physics convention)
/// to screen space (pixels, Y-down), with zoom and optional pixel snapping for
/// crisp pixel-art rendering. Pure math; the GL layer consumes the transforms.
/// <para>
/// <see cref="PixelsPerMeter"/> must match the physics world's
/// <c>World.PixelsPerMeter</c> so 1 world meter renders at the intended size.
/// </para>
/// </summary>
public sealed class Camera
{
    /// <summary>World-space point the camera centers on (meters).</summary>
    public Vec2 Position { get; set; }

    /// <summary>Zoom multiplier applied on top of <see cref="PixelsPerMeter"/> (1 = default).</summary>
    public float Zoom { get; set; } = 1f;

    /// <summary>Viewport width in pixels.</summary>
    public int ViewportWidth { get; set; } = 1280;

    /// <summary>Viewport height in pixels.</summary>
    public int ViewportHeight { get; set; } = 720;

    /// <summary>Pixels per world meter at zoom 1. Keep in sync with the physics world.</summary>
    public float PixelsPerMeter { get; set; } = 32f;

    /// <summary>When true, <see cref="WorldToScreen"/> rounds results to whole pixels.</summary>
    public bool PixelSnap { get; set; }

    /// <summary>Optional point the camera follows via <see cref="Update"/>.</summary>
    public Vec2? Target { get; set; }

    /// <summary>
    /// Follow smoothing time constant (s). 0 snaps instantly; larger values
    /// approach the target exponentially (never overshoot).
    /// </summary>
    public float SmoothTime { get; set; }

    /// <summary>Effective pixels per world meter (zoom applied).</summary>
    public float Scale => PixelsPerMeter * Zoom;

    /// <summary>World-space size of the viewport (meters).</summary>
    public Vec2 VisibleWorldSize => new(ViewportWidth / Scale, ViewportHeight / Scale);

    /// <summary>World point (meters) -> screen point (pixels, Y-down).</summary>
    public Vec2 WorldToScreen(Vec2 world)
    {
        float scale = Scale;
        float x = (world.X - Position.X) * scale + ViewportWidth * 0.5f;
        float y = ViewportHeight * 0.5f - (world.Y - Position.Y) * scale;

        if (PixelSnap)
        {
            x = System.MathF.Round(x);
            y = System.MathF.Round(y);
        }
        return new Vec2(x, y);
    }

    /// <summary>Screen point (pixels, Y-down) -> world point (meters). Inverse of <see cref="WorldToScreen"/> (snapping not inverted).</summary>
    public Vec2 ScreenToWorld(Vec2 screen)
    {
        float scale = Scale;
        float x = (screen.X - ViewportWidth * 0.5f) / scale + Position.X;
        float y = Position.Y + (ViewportHeight * 0.5f - screen.Y) / scale;
        return new Vec2(x, y);
    }

    /// <summary>
    /// Advance follow smoothing: move <see cref="Position"/> toward
    /// <see cref="Target"/> exponentially. No-op when no target is set.
    /// </summary>
    public void Update(float dt)
    {
        if (Target is not { } target) return;
        if (SmoothTime <= 0f)
        {
            Position = target;
            return;
        }

        float t = 1f - System.MathF.Exp(-dt / SmoothTime);
        Position = Vec2.Lerp(Position, target, t);
    }
}