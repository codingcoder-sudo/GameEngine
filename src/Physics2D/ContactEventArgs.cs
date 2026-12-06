using Physics2D.Math;

namespace Physics2D;

/// <summary>
/// Data delivered with <see cref="World.ContactStarted"/> and
/// <see cref="World.ContactEnded"/>. Bodies are reported in canonical order
/// (BodyA.Id &lt; BodyB.Id), and the normal points from A toward B.
/// </summary>
public sealed class ContactEventArgs
{
    /// <summary>Lower-id body's fixture.</summary>
    public Fixture FixtureA { get; }

    /// <summary>Higher-id body's fixture.</summary>
    public Fixture FixtureB { get; }

    /// <summary>World-space contact point (first manifold point).</summary>
    public Vec2 Point { get; }

    /// <summary>World-space contact normal, pointing from A toward B.</summary>
    public Vec2 Normal { get; }

    internal ContactEventArgs(Fixture fixtureA, Fixture fixtureB, Vec2 point, Vec2 normal)
    {
        FixtureA = fixtureA;
        FixtureB = fixtureB;
        Point = point;
        Normal = normal;
    }
}