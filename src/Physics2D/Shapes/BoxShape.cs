using System;
using Physics2D.Math;

namespace Physics2D.Shapes;

/// <summary>
/// Axis-aligned box centered at the shape origin. A thin wrapper around
/// <see cref="PolygonShape"/>.
/// </summary>
public class BoxShape : PolygonShape
{
    public Vec2 HalfExtents { get; }

    public static BoxShape Create(Vec2 halfExtents)
    {
        if (halfExtents.X <= 0 || halfExtents.Y <= 0)
            throw new ArgumentException("Half extents must be positive.", nameof(halfExtents));

        return new BoxShape(halfExtents, new[]
        {
            new Vec2(-halfExtents.X, -halfExtents.Y),
            new Vec2(halfExtents.X, -halfExtents.Y),
            new Vec2(halfExtents.X, halfExtents.Y),
            new Vec2(-halfExtents.X, halfExtents.Y),
        });
    }

    private BoxShape(Vec2 halfExtents, Vec2[] vertices) : base(vertices)
    {
        HalfExtents = halfExtents;
    }
}