using Physics2D.Math;

namespace Physics2D;

/// <summary>
/// Result of a successful raycast hit: the fixture that was struck, the world-space
/// hit point and surface normal, and the hit fraction along the ray.
/// </summary>
public readonly struct RayHit
{
    public Fixture Fixture { get; }

    /// <summary>Shortcut for <see cref="Fixture.Body"/>.</summary>
    public Body Body => Fixture.Body;

    /// <summary>World-space hit point.</summary>
    public Vec2 Point { get; }

    /// <summary>Outward surface normal at the hit point.</summary>
    public Vec2 Normal { get; }

    /// <summary>
    /// Hit distance divided by the ray direction length, so the hit point equals
    /// <c>origin + Fraction * direction</c>.
    /// </summary>
    public float Fraction { get; }

    internal RayHit(Fixture fixture, Vec2 point, Vec2 normal, float fraction)
    {
        Fixture = fixture;
        Point = point;
        Normal = normal;
        Fraction = fraction;
    }
}