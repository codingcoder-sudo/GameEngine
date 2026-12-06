using OpenTK.Mathematics;

namespace Game2D;

/// <summary>
/// Default per-category colors for debug rendering. The physics
/// <c>DebugDrawData</c> categories map 1:1 onto these; games may substitute
/// their own palette by building segments directly.
/// </summary>
public static class DebugDrawColors
{
    /// <summary>Polygon/box fixture outlines.</summary>
    public static readonly Vector4 Polygon = new(0.4f, 0.9f, 0.4f, 1f);

    /// <summary>Circle fixture outlines.</summary>
    public static readonly Vector4 Circle = new(0.4f, 0.8f, 1f, 1f);

    /// <summary>Body origin crosses (dynamic/kinematic bodies).</summary>
    public static readonly Vector4 Transform = new(1f, 0.9f, 0.3f, 1f);

    /// <summary>Contact normal segments at solved contact points.</summary>
    public static readonly Vector4 Contact = new(1f, 0.35f, 0.35f, 1f);

    /// <summary>Joint anchor-to-anchor lines.</summary>
    public static readonly Vector4 Joint = new(0.8f, 0.5f, 1f, 1f);
}